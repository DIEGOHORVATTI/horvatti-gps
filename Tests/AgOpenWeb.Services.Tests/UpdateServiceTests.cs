// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using AgOpenWeb.Models;
using AgOpenWeb.Services.Interfaces;
using AgOpenWeb.Services.Update;

namespace AgOpenWeb.Services.Tests;

/// <summary>The app's own updates: downloaded by themselves, only whole and only as published, never while the
/// machine works, and installed only when asked.</summary>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class UpdateServiceTests : IDisposable
{
    private const string Asset = "app.bin";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "uptest_" + Guid.NewGuid().ToString("N"));
    private readonly GitHub _hub = new();
    private readonly Installer _installer = new();
    private readonly UpdateService _updates;

    public UpdateServiceTests() => _updates = new UpdateService(_installer, null, _hub, "26.8.2", _dir);

    public void Dispose()
    {
        _updates.Dispose();
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private sealed class Installer : IUpdateInstaller
    {
        public string? AssetName { get; set; } = Asset;
        public List<string> Installed { get; } = new();
        public void Install(string path, Action<OperatorText> tell) => Installed.Add(path);
    }

    private sealed class GitHub : HttpMessageHandler
    {
        public string Tag = "v26.8.3";
        public byte[] File = Enumerable.Range(0, 300_000).Select(i => (byte)i).ToArray();
        public byte[]? Sent; // what is sent in place of the file
        public string Url = "https://github.com/DIEGOHORVATTI/horvatti-gps/releases/download/v26.8.3/app.bin";
        public bool Offline;
        public List<long?> From { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (Offline) throw new HttpRequestException("no network");
            if (request.RequestUri!.Host == "api.github.com")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonSerializer.Serialize(new
                    {
                        tag_name = Tag,
                        assets = new[] { new { name = Asset, size = File.Length, browser_download_url = Url,
                            digest = "sha256:" + Convert.ToHexString(SHA256.HashData(File)).ToLowerInvariant() } },
                    })),
                });
            long? from = request.Headers.Range?.Ranges.First().From;
            From.Add(from);
            return Task.FromResult(new HttpResponseMessage(from == null ? HttpStatusCode.OK : HttpStatusCode.PartialContent)
            {
                Content = new ByteArrayContent((Sent ?? File)[(int)(from ?? 0)..]),
            });
        }
    }

    [Test]
    public async Task A_new_version_is_downloaded_and_installed_only_when_asked()
    {
        Assert.That(await _updates.CheckAsync(), Is.True);
        Assert.That(_updates.Status, Is.EqualTo("ready|26.8.3"));
        Assert.That(_installer.Installed, Is.Empty);

        await _updates.InstallAsync(_ => { });
        Assert.That(File.ReadAllBytes(_installer.Installed.Single()), Is.EqualTo(_hub.File));

        await _updates.CheckAsync();
        Assert.That(_hub.From, Has.Count.EqualTo(1), "it is not downloaded twice");
    }

    [TestCase("v26.8.2")]
    [TestCase("v26.8.1")]
    public async Task The_same_or_an_older_version_is_left_alone(string tag)
    {
        _hub.Tag = tag;
        Assert.That(await _updates.CheckAsync(), Is.True);
        Assert.That(_updates.Status, Is.EqualTo("current"));
        Assert.That(_hub.From, Is.Empty);
    }

    [Test]
    public async Task A_later_patch_with_two_digits_is_newer()
    {
        _hub.Tag = "v26.8.10";
        await _updates.CheckAsync();
        Assert.That(_updates.Status, Is.EqualTo("ready|26.8.10"));
    }

    [Test]
    public async Task A_download_cut_short_goes_on_from_where_it_stopped()
    {
        _hub.Sent = _hub.File[..100_000];
        Assert.That(await _updates.CheckAsync(), Is.False, "tried again soon");
        Assert.That(_updates.Status, Is.EqualTo("offline"));

        _hub.Sent = null;
        await _updates.CheckAsync();
        Assert.That(_hub.From, Is.EqualTo(new long?[] { null, 100_000 }));
        Assert.That(_updates.Status, Is.EqualTo("ready|26.8.3"));
    }

    [Test]
    public async Task A_file_without_the_published_checksum_is_never_installed()
    {
        _hub.Sent = new byte[_hub.File.Length];
        Assert.That(await _updates.CheckAsync(), Is.False);
        await _updates.InstallAsync(_ => { });
        Assert.That(_installer.Installed, Is.Empty);
        Assert.That(Directory.GetFiles(_dir), Is.Empty);
    }

    [Test]
    public async Task A_file_changed_after_the_download_is_not_installed()
    {
        await _updates.CheckAsync();
        File.WriteAllText(Directory.GetFiles(_dir).Single(), "something else");
        OperatorText? told = null;
        await _updates.InstallAsync(t => told = t);
        Assert.That(_installer.Installed, Is.Empty);
        Assert.That(told, Is.Not.Null);
        Assert.That(_updates.Status, Is.EqualTo("ready|26.8.3"), "downloaded again");
    }

    [Test]
    public async Task A_file_from_another_place_is_refused()
    {
        _hub.Url = "https://example.com/app.bin";
        Assert.That(await _updates.CheckAsync(), Is.False);
        Assert.That(_hub.From, Is.Empty);
    }

    [Test]
    public async Task Nothing_is_downloaded_while_the_machine_works()
    {
        _installer.AssetName = null; // so that starting finds nothing to download
        bool works = true;
        _updates.Start(() => works);
        Assert.That(() => _updates.Status, Is.EqualTo("manual|26.8.3").After(5000, 20));
        _installer.AssetName = Asset;

        Assert.That(() => _updates.CheckAsync().Result ? "" : _updates.Status, Is.EqualTo("waiting|26.8.3").After(5000, 20));
        Assert.That(_hub.From, Is.Empty);

        works = false;
        await _updates.CheckAsync();
        Assert.That(_updates.Status, Is.EqualTo("ready|26.8.3"));
    }

    [Test]
    public async Task An_installation_that_cannot_replace_itself_only_tells()
    {
        _installer.AssetName = null;
        Assert.That(await _updates.CheckAsync(), Is.True);
        Assert.That(_updates.Status, Is.EqualTo("manual|26.8.3"));
        Assert.That(_hub.From, Is.Empty);
    }

    [Test]
    public async Task With_no_network_it_says_so_and_keeps_what_it_has()
    {
        _hub.Offline = true;
        Assert.That(await _updates.CheckAsync(), Is.False);
        Assert.That(_updates.Status, Is.EqualTo("offline"));

        _hub.Offline = false;
        await _updates.CheckAsync();
        _hub.Offline = true;
        await _updates.CheckAsync();
        Assert.That(_updates.Status, Is.EqualTo("ready|26.8.3"));
    }
}
