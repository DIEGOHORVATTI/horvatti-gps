// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using NUnit.Framework;

namespace AgOpenWeb.RemoteServer.Tests;

[TestFixture]
public class RegionTileTests
{
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 };
    private string _dir = null!;

    [SetUp]
    public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "AgOpenWeb_RegionTiles_" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    private static Task<byte[]> NoInternet(string url) => throw new HttpRequestException("offline");

    [Test]
    public async Task ATileSeenOnce_IsThereWithoutInternet()
    {
        Assert.That(await RegionTiles.GetAsync(_dir, 14, 5656, 8767, _ => Task.FromResult(Jpeg)), Is.EqualTo(Jpeg));
        Assert.That(await RegionTiles.GetAsync(_dir, 14, 5656, 8767, NoInternet), Is.EqualTo(Jpeg));
        Assert.That(Directory.GetFiles(_dir), Has.Length.EqualTo(1), "no temporary file left behind");
    }

    [Test]
    public async Task NeverSeen_WithoutInternet_IsNull() =>
        Assert.That(await RegionTiles.GetAsync(_dir, 14, 1, 1, NoInternet), Is.Null);

    [Test]
    public async Task ALoginPage_IsNotKept()
    {
        var html = "<html>login</html>"u8.ToArray();
        Assert.That(await RegionTiles.GetAsync(_dir, 14, 1, 1, _ => Task.FromResult(html)), Is.Null);
        Assert.That(await RegionTiles.GetAsync(_dir, 14, 1, 1, _ => Task.FromResult(Jpeg)), Is.EqualTo(Jpeg));
    }

    [TestCase("14/5656/8767", true)]
    [TestCase("0/0/0", true)]
    [TestCase("15/1/1", false)]       // finer than the source
    [TestCase("2/4/0", false)]        // outside the world
    [TestCase("2/-1/0", false)]
    [TestCase("2/1", false)]
    [TestCase("../../etc", false)]
    public void OnlyTilesOfTheMap(string path, bool good) =>
        Assert.That(RegionTiles.TryParse(path, out _, out _, out _), Is.EqualTo(good));

    [Test]
    public void TheServerWantsRowBeforeColumn() =>
        Assert.That(RegionTiles.Url(14, 5656, 8767), Does.EndWith("/14/8767/5656.jpg"));
}
