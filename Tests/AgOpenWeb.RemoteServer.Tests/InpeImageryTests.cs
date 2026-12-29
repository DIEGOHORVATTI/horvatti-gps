// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using NUnit.Framework;

namespace AgOpenWeb.RemoteServer.Tests;

[TestFixture]
public class InpeImageryTests
{
    private const string Scene = "217/129/2026/8/CBERS4A_WPM_PCA_RGB321_20260831_217_129";
    private string _dir = null!;

    [SetUp]
    public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "AgOpenWeb_Inpe_" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    private static InpeImagery.Request Parse(string path)
    {
        Assert.That(InpeImagery.TryParse(path, out var r), Is.True, path);
        return r;
    }

    [TestCase(Scene + ".png", true)]
    [TestCase(Scene + ".tif/1000/500", true)]
    [TestCase("list/-126/-558", true)]
    [TestCase("list/-900/0", false)]
    [TestCase(Scene + ".tif", false)]             // the whole 5 GB
    [TestCase(Scene + ".tif/0/0", false)]
    [TestCase(Scene + ".tif/0/2000000", false)]
    [TestCase("../../../etc/passwd", false)]
    [TestCase("217/129/2026/8/other.tif/0/10", false)]
    [TestCase("https://example.com/a.png", false)]
    public void OnlyInpesPhotos(string path, bool good) =>
        Assert.That(InpeImagery.TryParse(path, out _), Is.EqualTo(good));

    [Test]
    public void TheListAsksAroundThePlace_InPlainNumbers() =>
        Assert.That(Parse("list/-126/-558").Url, Does.EndWith("bbox=-55.85,-12.65,-55.75,-12.55"));

    [Test]
    public async Task ABlockSeenOnce_IsThereWithoutInternet()
    {
        var r = Parse(Scene + ".tif/1000/4");
        var block = new byte[] { 1, 2, 3, 4 };
        Assert.That(await InpeImagery.GetAsync(_dir, r, _ => Task.FromResult<byte[]?>(block)), Is.EqualTo(block));
        Assert.That(await InpeImagery.GetAsync(_dir, r, _ => throw new HttpRequestException()), Is.EqualTo(block));
    }

    [Test]
    public async Task ACutOffBlock_IsNotKept()
    {
        var r = Parse(Scene + ".tif/1000/4");
        Assert.That(await InpeImagery.GetAsync(_dir, r, _ => Task.FromResult<byte[]?>(new byte[] { 1, 2 })), Is.Null);
        Assert.That(Directory.Exists(_dir), Is.False);
    }

    [Test]
    public async Task AnOldList_IsAskedForAgain_AndServesOffline()
    {
        var r = Parse("list/-126/-558");
        byte[] first = "{1}"u8.ToArray(), second = "{2}"u8.ToArray();
        await InpeImagery.GetAsync(_dir, r, _ => Task.FromResult<byte[]?>(first));
        Assert.That(await InpeImagery.GetAsync(_dir, r, _ => Task.FromResult<byte[]?>(second)), Is.EqualTo(first), "still fresh");
        File.SetLastWriteTimeUtc(Path.Combine(_dir, r.File), DateTime.UtcNow.AddDays(-8));
        Assert.That(await InpeImagery.GetAsync(_dir, r, _ => throw new HttpRequestException()), Is.EqualTo(first), "offline");
        Assert.That(await InpeImagery.GetAsync(_dir, r, _ => Task.FromResult<byte[]?>(second)), Is.EqualTo(second));
    }
}
