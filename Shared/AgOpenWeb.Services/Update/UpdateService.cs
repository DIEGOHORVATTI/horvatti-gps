// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AgOpenWeb.Models;
using AgOpenWeb.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgOpenWeb.Services.Update;

/// <summary>
/// Keeps the app up to date: asks GitHub for the latest release, downloads it by itself and keeps it until the
/// operator installs it. Nothing is ever installed by itself, and nothing is downloaded while the machine works
/// (<see cref="Start"/>'s <c>working</c>): the RTK corrections may share that connection. A download cut short goes on
/// from where it stopped. A file is used only when it has the SHA-256 the release publishes for it.
/// <para>Thread: one check at a time (<see cref="_gate"/>), on thread pool threads, which own the files and write
/// <see cref="Status"/>; any thread may read it, and <see cref="Changed"/> is raised on the writing thread.</para>
/// </summary>
public sealed class UpdateService : IDisposable
{
    public const string ReleasesPage = "https://github.com/DIEGOHORVATTI/horvatti-gps/releases/latest";
    private const string Api = "https://api.github.com/repos/DIEGOHORVATTI/horvatti-gps/releases/latest";
    private const string Downloads = "https://github.com/DIEGOHORVATTI/horvatti-gps/releases/download/";

    private static readonly TimeSpan CheckEvery = TimeSpan.FromHours(6);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan QuietLink = TimeSpan.FromSeconds(60);

    private readonly IUpdateInstaller? _installer;
    private readonly HttpClient _http;
    private readonly Version? _current;
    private readonly string _folder;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private Func<bool> _working = () => false;
    private volatile string _status = "";
    private volatile Ready? _ready;

    // What an installer tells the operator: here, where the texts to translate are collected from (Shared).
    public static readonly OperatorText NotInstalled = OperatorText.Say("The update was not installed.");
    public static readonly OperatorText AllowInstalls = OperatorText.Say("Allow Horvatti GPS to install, go back and tap Update again.");

    private sealed record Ready(string Path, string Sha256);

    public UpdateService(IUpdateInstaller? installer = null, ILogger<UpdateService>? logger = null)
        : this(installer, logger, null, AppBuild.Read().Version, Path.Combine(Path.GetTempPath(), "horvatti-gps-update")) { }

    internal UpdateService(IUpdateInstaller? installer, ILogger? logger, HttpMessageHandler? handler, string version, string folder)
    {
        _installer = installer;
        _logger = logger ?? NullLogger.Instance;
        _http = handler != null ? new HttpClient(handler) : new HttpClient();
        _http.Timeout = TimeSpan.FromSeconds(30); // until the headers; a download's own silence is timed in Download
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("horvatti-gps"); // GitHub refuses a request without one
        _current = Version.TryParse(version, out var v) ? v : null;
        _folder = folder;
    }

    /// <summary>What the page shows: "" (no updates on this head), <c>checking</c>, <c>current</c>, <c>offline</c>,
    /// <c>waiting|version</c> (the machine works), <c>downloading|version|percent</c>, <c>ready|version</c>,
    /// <c>manual|version</c> (this installation can't replace itself).</summary>
    public string Status
    {
        get => _status;
        private set
        {
            if (_status == value) return;
            _status = value;
            Changed?.Invoke();
        }
    }

    public event Action? Changed;

    /// <summary>Look for a new version now and every few hours. <paramref name="working"/> is read from thread pool threads.</summary>
    public void Start(Func<bool> working)
    {
        _working = working;
        if (_installer == null || _current == null) return;
        _ = Task.Run(async () =>
        {
            try
            {
                while (true)
                    await Task.Delay(await CheckAsync().ConfigureAwait(false) ? CheckEvery : RetryAfter, _stop.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { /* the app stops */ }
        });
    }

    /// <summary>Look for a new version and download it. False when it is worth trying again soon.</summary>
    public async Task<bool> CheckAsync()
    {
        if (_installer == null || _current == null) return true;
        if (!await _gate.WaitAsync(0).ConfigureAwait(false)) return true; // one is running
        try
        {
            if (_ready == null) Status = "checking";
            return await FindAndDownload(_installer.AssetName, _current).ConfigureAwait(false);
        }
        catch (Exception ex) when (!_stop.IsCancellationRequested)
        {
            _logger.LogInformation("[Update] not done, tried again later: {Message}", ex.Message);
            if (_ready == null) Status = "offline";
            return false;
        }
        finally { _gate.Release(); }
    }

    private async Task<bool> FindAndDownload(string? assetName, Version current)
    {
        using var release = JsonDocument.Parse(await _http.GetStringAsync(Api, _stop.Token).ConfigureAwait(false));
        var version = Version.Parse(release.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v'));
        if (version <= current)
        {
            _ready = null;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true); // this service's own: the version now running
            Status = "current";
            return true;
        }
        if (assetName == null) { Status = "manual|" + version; return true; }

        // A release is visible a moment before its files are all there: none, or no checksum yet, is tried again.
        var asset = release.RootElement.GetProperty("assets").EnumerateArray().First(a => a.GetProperty("name").GetString() == assetName);
        string url = asset.GetProperty("browser_download_url").GetString()!;
        string digest = asset.GetProperty("digest").GetString() ?? "";
        long size = asset.GetProperty("size").GetInt64();
        if (!url.StartsWith(Downloads, StringComparison.Ordinal) || !digest.StartsWith("sha256:", StringComparison.Ordinal))
            throw new InvalidDataException("the release's file has no checksum, or is not this project's");

        var found = new Ready(Path.Combine(_folder, version + "-" + assetName), digest["sha256:".Length..]);
        if (found != _ready)
        {
            _ready = null;
            if (!Matches(found))
            {
                if (_working()) { Status = "waiting|" + version; return false; }
                string part = found.Path + ".part";
                Directory.CreateDirectory(_folder);
                foreach (var old in Directory.GetFiles(_folder).Where(f => f != part)) File.Delete(old);
                if (!await Download(url, part, size, version).ConfigureAwait(false)) { Status = "waiting|" + version; return false; }
                if (!Matches(found with { Path = part }))
                {
                    File.Delete(part);
                    throw new InvalidDataException("the downloaded file does not have the release's checksum");
                }
                File.Move(part, found.Path, true);
            }
            _ready = found;
            _logger.LogInformation("[Update] version {Version} is downloaded", version);
        }
        Status = "ready|" + version;
        return true;
    }

    /// <summary>Download to <paramref name="part"/>, after what is there already. False when the machine started working.</summary>
    private async Task<bool> Download(string url, string part, long size, Version version)
    {
        long have = File.Exists(part) ? new FileInfo(part).Length : 0;
        if (have == size) return true;
        if (have > size) have = 0;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (have > 0) request.Headers.Range = new RangeHeaderValue(have, null);
        using var reply = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, _stop.Token).ConfigureAwait(false);
        reply.EnsureSuccessStatusCode();
        if (reply.StatusCode != HttpStatusCode.PartialContent) have = 0; // sent whole

        using var quiet = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        await using var from = await reply.Content.ReadAsStreamAsync(quiet.Token).ConfigureAwait(false);
        await using var to = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write);
        var buffer = new byte[81920];
        while (true)
        {
            Status = $"downloading|{version}|{have * 20 / size * 5}"; // by 5 %: each change is a frame to every screen
            if (_working()) return false;
            quiet.CancelAfter(QuietLink);
            int n = await from.ReadAsync(buffer, quiet.Token).ConfigureAwait(false);
            if (n == 0) break;
            if ((have += n) > size) throw new InvalidDataException("the file is longer than the release says");
            await to.WriteAsync(buffer.AsMemory(0, n), quiet.Token).ConfigureAwait(false);
        }
        return have == size ? true : throw new IOException("the download was cut short");
    }

    private static bool Matches(Ready file)
    {
        if (!File.Exists(file.Path)) return false;
        using var stream = File.OpenRead(file.Path);
        return Convert.ToHexString(SHA256.HashData(stream)).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Install the downloaded version, checked once more: the file has been lying in a temporary folder.
    /// The caller has made sure that the machine stands still and that the work is saved.</summary>
    public Task InstallAsync(Action<OperatorText> tell) => Task.Run(async () =>
    {
        if (_installer == null || _ready is not { } ready) return;
        try
        {
            if (Matches(ready)) { _installer.Install(ready.Path, tell); return; }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[Update] not installed");
            tell(NotInstalled);
            return;
        }
        _ready = null;
        tell(OperatorText.Say("The update file was damaged. Downloading it again."));
        await CheckAsync().ConfigureAwait(false);
    });

    public void Dispose()
    {
        _stop.Cancel();
        _http.Dispose();
    }
}
