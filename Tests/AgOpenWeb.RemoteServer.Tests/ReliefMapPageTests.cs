// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics;
using NUnit.Framework;

namespace AgOpenWeb.RemoteServer.Tests;

/// <summary>
/// The relief map (<c>js/relief.js</c>, run in node): only an RTK fix gives a height, a place driven twice is the
/// mean of both, north is up, the ground between two passes is filled and the ground nobody drove stays clear.
/// </summary>
[TestFixture]
public class ReliefMapPageTests
{
    private const string Script = """
        const document = {}, localStorage = { getItem: () => null };
        const lonToE = lon => lon * 1000, latToN = lat => lat * 1000; // a degree is a kilometre here
        SOURCE
        const taken = addReliefRows([
          'latitude,longitude,elevation,fixQuality,easting,northing,heading,roll',
          '0.0,0.0,100.000,4,0,0,0,0',
          '0.0,0.0,102.000,4,0,0,0,0',     // the same place again: the mean, 101
          '0.0,0.024,105.000,4,0,0,0,0',   // 24 m east
          '0.1,0.0,111.000,4,0,0,0,0',     // 100 m north
          '0.05,0.0,900.000,5,0,0,0,0',    // RTK float: not taken
          '0.05,0.0,900.000,1,0,0,0,0',    // plain GPS: not taken
          '90.0,0.0,900.000,4,0,0,0,0',    // far from the field: not taken
          ''].join('\n'));
        const p = reliefPicture([...relief.cells.values()]);
        const at = (x, y) => { const o = 4 * ((p.w - 1 - (y - p.y)) * p.w + x - p.x); return [...p.px.slice(o, o + 4)]; };
        const one = reliefPicture([{ x: 0, y: 0, sum: 5, n: 1 }]);
        const wide = reliefPicture([{ x: 0, y: 0, sum: 5, n: 1 }, { x: 4000, y: 0, sum: 9, n: 1 }]);
        console.log(JSON.stringify([taken, relief.cells.size, at(0, 0), at(0, 25), at(3, 0)[3], at(0, 12)[3], one.span, wide.w <= 512]));
        """;

    [Test]
    public void The_picture_shows_the_heights_measured_with_an_RTK_fix()
    {
        var source = File.ReadAllText(Path.Combine(WwwRoot(), "js", "relief.js"));
        // Points taken, places, the lowest and the highest colour, between the passes, far from both, flat ground, size.
        Assert.That(Node(Script.Replace("SOURCE", source)).Trim(),
            Is.EqualTo("[4,3,[68,1,84,190],[253,231,37,190],190,0,1,true]"));
    }

    private static string Node(string script)
    {
        var path = Path.Combine(Path.GetTempPath(), "aow-relief-" + Guid.NewGuid().ToString("N") + ".js");
        File.WriteAllText(path, script);
        try
        {
            var start = new ProcessStartInfo("node") { RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add(path);
            Process p;
            try { p = Process.Start(start)!; }
            catch (System.ComponentModel.Win32Exception) { Assert.Ignore("node is not installed"); throw; }
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEnd();
            Assert.That(p.WaitForExit(30_000), Is.True, "node did not finish");
            Assert.That(p.ExitCode, Is.Zero, stderr);
            return stdout.Result;
        }
        finally { File.Delete(path); }
    }

    private static string WwwRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AgOpenWeb.sln"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null, "the repo root (AgOpenWeb.sln) above the test's folder");
        return Path.Combine(dir!.FullName, "Shared", "AgOpenWeb.RemoteServer", "wwwroot");
    }
}
