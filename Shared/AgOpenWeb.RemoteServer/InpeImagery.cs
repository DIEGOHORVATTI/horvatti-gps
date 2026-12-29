// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace AgOpenWeb.RemoteServer;

/// <summary>
/// INPE's CBERS-4A photos of Brazil and its neighbours, 2 m a pixel (CC BY 4.0: may be stored and used
/// commercially, with the credit on the map). A photo is one GeoTIFF of 5 GB made of small blocks: the
/// page (js/inpe.js) asks for the blocks it draws, and each is kept on disk for days without internet.
/// The page may only name INPE's own photos: this is no open proxy. Runs on the web server's request
/// threads; the only shared state is the files (<see cref="RegionTiles.KeepAsync"/>).
/// </summary>
internal static class InpeImagery
{
    private const string Photos = "https://data.inpe.br/bdc/data/CB4A-WPM-PCA-FUSED/v001/";
    private const int MaxBytes = 1 << 20; // a block unpacked is 0.75 MB
    private static readonly TimeSpan ListAge = TimeSpan.FromDays(7);

    /// <summary>What to fetch, and the name to keep it under. Length 0: the whole file.</summary>
    internal readonly record struct Request(string Url, string File, long Offset, int Length, bool IsList);

    private static readonly Regex Photo = new(
        @"^(\d{3}/\d{3}/\d{4}/\d{1,2}/)(CBERS4A_WPM_PCA_RGB321_\d{8}_\d{3}_\d{3})(?:\.png|\.tif/(\d{1,12})/(\d{1,7}))$",
        RegexOptions.CultureInvariant);
    // The photos over a place, by tenths of a degree.
    private static readonly Regex List = new(@"^list/(-?\d{1,3})/(-?\d{1,4})$", RegexOptions.CultureInvariant);

    internal static bool TryParse(string path, out Request request)
    {
        request = default;
        var inv = CultureInfo.InvariantCulture;
        if (List.Match(path) is { Success: true } l)
        {
            double lat = int.Parse(l.Groups[1].Value, inv) / 10.0, lon = int.Parse(l.Groups[2].Value, inv) / 10.0;
            if (Math.Abs(lat) > 85 || Math.Abs(lon) > 179) return false;
            request = new(string.Create(inv,
                $"https://data.inpe.br/bdc/stac/v1/search?collections=CB4A-WPM-PCA-FUSED-1&limit=40&bbox={lon - 0.05:0.00},{lat - 0.05:0.00},{lon + 0.05:0.00},{lat + 0.05:0.00}"),
                $"list_{l.Groups[1].Value}_{l.Groups[2].Value}.json", 0, 0, true);
            return true;
        }
        if (Photo.Match(path) is not { Success: true } p) return false;
        string name = p.Groups[2].Value;
        if (!p.Groups[3].Success)
        {
            request = new(Photos + path, name + ".png", 0, 0, false);
            return true;
        }
        long offset = long.Parse(p.Groups[3].Value, inv);
        int length = int.Parse(p.Groups[4].Value, inv);
        if (length is < 1 or > MaxBytes) return false;
        request = new(Photos + p.Groups[1].Value + name + ".tif", string.Create(inv, $"{name}_{offset}_{length}.bin"), offset, length, false);
        return true;
    }

    /// <summary>From <paramref name="dir"/>, else fetched and kept there; null when neither has it. A list
    /// is asked for again after a week, and the old one serves while there is no internet.</summary>
    internal static async Task<byte[]?> GetAsync(string dir, Request r, Func<Request, Task<byte[]?>> fetch)
    {
        var file = Path.Combine(dir, r.File);
        byte[]? kept = null;
        try { if (File.Exists(file)) kept = await File.ReadAllBytesAsync(file).ConfigureAwait(false); }
        catch (IOException) { /* unreadable: ask for it again */ }
        if (kept is not null && !(r.IsList && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) > ListAge)) return kept;
        byte[]? bytes;
        try { bytes = await fetch(r).ConfigureAwait(false); }
        catch { return kept; } // no internet
        if (bytes is null || !IsWhole(r, bytes)) return kept;
        await RegionTiles.KeepAsync(file, bytes).ConfigureAwait(false);
        return bytes;
    }

    // A login page or a cut-off reply is not kept.
    private static bool IsWhole(Request r, byte[] b) =>
        r.IsList ? b.Length > 0 && b[0] == '{'
        : r.Length > 0 ? b.Length == r.Length
        : b.Length > 4 && b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G';
}
