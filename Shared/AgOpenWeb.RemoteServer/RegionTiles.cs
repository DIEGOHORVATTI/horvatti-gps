// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System;
using System.IO;
using System.Threading.Tasks;

namespace AgOpenWeb.RemoteServer;

/// <summary>
/// The satellite map of the region, kept on disk: every tile seen once is there without internet.
/// Sentinel-2 cloudless 2016 by EOX: CC BY 4.0, so it may be stored and used commercially, with its
/// credit on the map (#map-credit). Its years from 2018 are non-commercial, and Bing's terms forbid
/// storing: neither may be put here. Runs on the web server's request threads; the only shared state
/// is the files, each written whole under its own name and then moved into place.
/// </summary>
// ponytail: EOX's public server, fine for a few machines; serve our own copy before selling at scale.
internal static class RegionTiles
{
    /// <summary>10 m a pixel is all the source has.</summary>
    internal const int MaxZoom = 14;

    internal static string Url(int z, int x, int y) =>
        FormattableString.Invariant($"https://tiles.maps.eox.at/wmts/1.0.0/s2cloudless_3857/default/g/{z}/{y}/{x}.jpg");

    /// <summary>Read "z/x/y"; false for anything that is not a tile of the map.</summary>
    internal static bool TryParse(string path, out int z, out int x, out int y)
    {
        z = x = y = 0;
        var p = path.Split('/');
        return p.Length == 3 && Number(p[0], out z) && Number(p[1], out x) && Number(p[2], out y)
            && z <= MaxZoom && x < 1 << z && y < 1 << z;
        static bool Number(string s, out int n) => int.TryParse(s, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out n);
    }

    /// <summary>The tile from <paramref name="dir"/>, else fetched and kept there; null when neither has it.</summary>
    internal static async Task<byte[]?> GetAsync(string dir, int z, int x, int y, Func<string, Task<byte[]>> fetch)
    {
        var file = Path.Combine(dir, FormattableString.Invariant($"{z}-{x}-{y}.jpg"));
        try { if (File.Exists(file)) return await File.ReadAllBytesAsync(file).ConfigureAwait(false); }
        catch (IOException) { /* unreadable: ask for it again */ }
        byte[] bytes;
        try { bytes = await fetch(Url(z, x, y)).ConfigureAwait(false); }
        catch { return null; } // no internet
        // A Wi-Fi login page also answers 200: only a JPEG is kept.
        if (bytes.Length < 3 || bytes[0] != 0xFF || bytes[1] != 0xD8 || bytes[2] != 0xFF) return null;
        await KeepAsync(file, bytes).ConfigureAwait(false);
        return bytes;
    }

    /// <summary>Write a fetched file whole, then move it into place: a reader never sees half of one.</summary>
    internal static async Task KeepAsync(string file, byte[] bytes)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var temp = file + "." + Guid.NewGuid().ToString("N");
            await File.WriteAllBytesAsync(temp, bytes).ConfigureAwait(false);
            File.Move(temp, file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* disk full: shown, not kept */ }
    }
}
