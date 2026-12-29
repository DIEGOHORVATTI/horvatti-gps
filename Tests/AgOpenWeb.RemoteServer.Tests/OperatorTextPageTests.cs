// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics;
using NUnit.Framework;
using AgOpenWeb.Models;

namespace AgOpenWeb.RemoteServer.Tests;

/// <summary>
/// The page's side of <see cref="OperatorText"/> (js/operator-text.js), run under node with the page's tr and fmtUnit
/// stood in for: each sentence is translated on its own and filled in, a length in the operator's units.
/// </summary>
[TestFixture]
public class OperatorTextPageTests
{
    private static string WwwRoot()
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AgOpenWeb.sln"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "Shared", "AgOpenWeb.RemoteServer", "wwwroot");
    }

    /// <summary>The script run with a dictionary of translations and the unit system; what operatorText gives back.</summary>
    private static string Page(string wire, bool imperial)
    {
        var script = File.ReadAllText(Path.Combine(WwwRoot(), "js", "operator-text.js"));
        var stubs = """
            const dict = { 'No U-turn:': 'Sem meia-volta:', 'The turn would be {needed} long; Max Turn Length is {have}.': 'A volta teria {needed}; o máximo é {have}.' };
            const fill = (s, p) => s.replace(/\{(\w+)\}/g, (m, n) => (n in p ? String(p[n]) : m));
            function tr(key, params) { return fill(dict[key] || key, params || {}); }
            const I18n = { host: s => 'host(' + s + ')' };
            function fmtUnit(v, u, dec) { return IMPERIAL && u === 'm' ? (v * 3.28084).toFixed(dec) + ' ft' : v.toFixed(dec) + ' ' + u; }
            """;
        return Node($"const IMPERIAL = {(imperial ? "true" : "false")};\n{stubs}\n{script}\nprocess.stdout.write(operatorText(JSON.parse(process.argv[2])));", wire);
    }

    /// <summary>What the page shows of a message the host made in plain English, with the real i18n.js and pt-BR.json.</summary>
    private static string InPortuguese(string message) => Node($$"""
        const noop = () => {};
        const document = { body: { nodeType: 0 }, documentElement: {} }, Node = { TEXT_NODE: 3, ELEMENT_NODE: 1 };
        const localStorage = { getItem: () => null, setItem: noop };
        class MutationObserver { observe() {} disconnect() {} }
        const dict = {{File.ReadAllText(Path.Combine(WwwRoot(), "i18n", "pt-BR.json"))}};
        const fetch = async () => ({ ok: true, json: async () => dict });
        {{File.ReadAllText(Path.Combine(WwwRoot(), "i18n.js"))}}
        I18n.setLanguage('pt-BR').then(() => process.stdout.write(I18n.host(JSON.parse(process.argv[2]))));
        """, message);

    private static string Node(string main, string wire)
    {
        var file = Path.Combine(Path.GetTempPath(), $"operator-text-{Guid.NewGuid():N}.js");
        File.WriteAllText(file, main);
        try
        {
            // Node writes UTF-8; without saying so the output is read in the console's code page (Windows).
            var psi = new ProcessStartInfo("node")
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
                StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8,
            };
            psi.ArgumentList.Add(file);
            psi.ArgumentList.Add(System.Text.Json.JsonSerializer.Serialize(wire));
            Process p;
            try { p = Process.Start(psi)!; }
            catch (System.ComponentModel.Win32Exception) { Assert.Ignore("node is not installed"); throw; }
            string output = p.StandardOutput.ReadToEnd(), error = p.StandardError.ReadToEnd();
            p.WaitForExit();
            Assert.That(p.ExitCode, Is.Zero, error);
            return output;
        }
        finally { File.Delete(file); }
    }

    [TestCase("AutoSteer off: vehicle settings changed", "Piloto desligado: a configuração do veículo mudou")]
    [TestCase("AutoSteer disengaged - above maximum steering speed (25 kph)", "Piloto desligado: acima da velocidade máxima (25 km/h)")]
    [TestCase("AutoSteer off: steer module stopped steering (switch, button or kickout), pressure sensor 80% (trip point 70%)",
        "Piloto desligado: o módulo da direção parou de dirigir (chave, botão ou desarme), sensor de pressão 80% (limite 70%)")]
    [TestCase("GPS positions: arriving with gaps, about 12% missing (8.8 of 10 a second). Check the network cable to the modules (Wi-Fi is not a link for module data)",
        "Posições do GPS: chegando com falhas, faltam cerca de 12% (8.8 de 10 por segundo). Confira o cabo de rede dos módulos (Wi-Fi não serve para os dados dos módulos)")]
    [TestCase("AutoSteer, the sections and the steer wizard turned off at 10:20:30: the screen in control lost its connection",
        "Desligado às 10:20:30: Piloto, as seções e o assistente do piloto. A tela no comando perdeu a conexão")]
    [TestCase("rtk.example:2101 closed the connection. Trying again in 5 s.", "rtk.example:2101 fechou a conexão. Nova tentativa em 5 s.")]
    [TestCase("Not tested: the WAS zero, the CPD circle. AutoSteer will steer with the values as typed; a sensor or motor wired the other way was not caught. Go Back to run them, or Finish to keep what is there.",
        "Não testado: o zero do WAS, o círculo das contagens por grau. O piloto vai dirigir com os valores digitados; um sensor ou motor ligado ao contrário não foi detectado. Toque em Voltar para fazer os testes, ou em Concluir para manter como está.")]
    [TestCase("There is already a track called 'Back'", "Já existe uma linha chamada 'Back'")]
    [TestCase("Right max: 32.1\nLeft max: 31.0", "Máximo à direita: 32.1\nMáximo à esquerda: 31.0")]
    [TestCase("Disk quota exceeded on volume 3", "Disk quota exceeded on volume 3")]
    public void What_the_host_says_in_plain_English_is_shown_in_the_operators_language(string said, string shown) =>
        Assert.That(InPortuguese(said), Is.EqualTo(shown));

    /// <summary>Portuguese is the language Horvatti GPS is sold in: no text is left in English, but for the
    /// names that are the same in both.</summary>
    [Test]
    public void Every_text_has_its_Portuguese()
    {
        static Dictionary<string, string> Read(string file) => System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(WwwRoot(), "i18n", file)))!;
        var portuguese = Read("pt-BR.json");
        string[] same = { "AgShare API", "GPS {gps}% · IMU {imu}%", "IMU (PGN 211)", "Pure Pursuit", "Pure Pursuit / Stanley", "VT {n}" };
        Assert.That(Read("en.json").Keys.Where(k => k.Contains(' ') && string.IsNullOrEmpty(portuguese.GetValueOrDefault(k))).Except(same), Is.Empty);
    }

    private static readonly OperatorText TooLong = OperatorText.Say("No U-turn:")
        .ThenSay("The turn would be {needed} long; Max Turn Length is {have}.", OperatorText.Metres("needed", 55), OperatorText.Metres("have", 20))
        .ThenSay("Take over manually at the end of this pass.");

    [Test]
    public void Each_sentence_is_translated_and_filled_in() =>
        Assert.That(Page(TooLong.Wire, imperial: false),
            Is.EqualTo("Sem meia-volta: A volta teria 55 m; o máximo é 20 m. Take over manually at the end of this pass."));

    [Test]
    public void A_length_is_in_the_operators_units() =>
        Assert.That(Page(TooLong.Wire, imperial: true), Does.Contain("A volta teria 180 ft; o máximo é 66 ft."));

    [Test]
    public void A_plain_message_goes_to_the_host_translation() =>
        Assert.That(Page("Enable autosteer first", imperial: false), Is.EqualTo("host(Enable autosteer first)"));
}
