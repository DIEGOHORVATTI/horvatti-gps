#!/usr/bin/env python3
# AgOpenWeb
# Copyright (C) 2024-2026 AgOpenWeb Contributors
# SPDX-License-Identifier: Apache-2.0

"""Regenerate the web client's English source strings (wwwroot/i18n/en.json).

The key of every entry is the English text itself (see Docs/TRANSLATIONS.md). Strings
come from:
  * index.html — text and title / placeholder / aria-label attributes, outside
    <script>, <style> and translate="no" elements;
  * js/*.js — tr('…') calls, and text inside HTML that the script builds (">text<");
  * Shared/**/*.cs — what the host tells the operator in words the page translates:
    the literal templates of OperatorText.Say("…") and .ThenSay("…"); and what it says in
    plain English (ReportFailure, ShowToast, why AutoSteer went off, the steer wizard), a value
    in it as {0}, {1} …: "AutoSteer off: {0}". The page finds the template of such a message
    and translates it, and the words put in it (I18n.host in i18n.js).

Usage:
  Tools/i18n-extract.py           rewrite en.json
  Tools/i18n-extract.py --check   exit 1 if en.json is out of date (CI / tests)
"""
import json
import re
import sys
from html.parser import HTMLParser
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
WWW = ROOT / "Shared/AgOpenWeb.RemoteServer/wwwroot"
OUT = WWW / "i18n/en.json"
ATTRS = ("title", "placeholder", "aria-label")
VOID = {"area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta",
        "source", "track", "wbr"}


def norm(s):
    """As the loader does: collapse whitespace; "Wheelbase (" before a unit label is "Wheelbase",
    the label "Speed:" is "Speed"."""
    return re.sub(r"\s+", " ", re.sub(r"\s*[(:]?\s*$", "", s)).strip()


def translatable(s):
    """Two letters in a row somewhere, so "—", "0.0" and "✕" are left alone."""
    return re.search(r"[^\W\d_]{2}", s) is not None


class HtmlStrings(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.found = set()
        self.skip = []      # open tags inside which text is not collected

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        skipping = bool(self.skip)
        if tag in ("script", "style") or a.get("translate") == "no" or skipping:
            if tag not in VOID:
                self.skip.append(tag)
            if skipping or a.get("translate") == "no":
                return
        for name in ATTRS:
            if a.get(name):
                self.add(a[name])

    def handle_endtag(self, tag):
        if self.skip and self.skip[-1] == tag:
            self.skip.pop()

    def handle_data(self, data):
        if not self.skip:
            self.add(data)

    def add(self, s):
        s = norm(s)
        if translatable(s):
            self.found.add(s)


STR = r"""'((?:[^'\\\n]|\\.)*)'|"((?:[^"\\\n]|\\.)*)"|`((?:[^`\\]|\\.)*)`"""


def unescape_js(s):
    return re.sub(r"\\(.)", lambda m: {"n": "\n", "t": "\t"}.get(m.group(1), m.group(1)), s)


def js_strings(src):
    found = set()

    def add(s):
        s = norm(unescape_js(s))
        if translatable(s) and "${" not in s:
            found.add(s)

    # tr('…') — explicit, may carry {placeholders}.
    for m in re.finditer(r"(?<![\w.$])tr\(\s*(?:" + STR + ")", src):
        add(next(g for g in m.groups() if g is not None))

    # ">text<" inside any string literal (HTML the script builds).
    for m in re.finditer(STR, src):
        lit = next(g for g in m.groups() if g is not None)
        if re.search(r"</?[a-zA-Z]", lit):
            for text in re.findall(r">([^<>]+)<", lit):
                add(text)
            for name in ATTRS:
                for text in re.findall(name + r'="([^"]+)"', lit):
                    add(text)

    return found


# OperatorText.Say("…") / .ThenSay("…"): a plain C# string literal as the first argument.
HOST_TEXT = re.compile(r'(?:OperatorText\.Say|\.ThenSay)\(\s*"((?:[^"\\\n]|\\.)*)"')


# What the host says in plain English. Every sentence of these files (log lines left out) ...
HOST_FILES = ("AgOpenWeb.ViewModels/Wizards/**/*.cs", "AgOpenWeb.Services/DataQuality/*Sensor.cs",
              "AgOpenWeb.Services/DataQuality/StreamQualityMonitor.cs", "AgOpenWeb.Services/SettingRefusalReporter.cs",
              "AgOpenWeb.Services/Pipeline/Cycle/AutoSteerRules.cs", "AgOpenWeb.Models/BoundaryChecks.cs",
              "AgOpenWeb.Models/Configuration/VehicleToolLimits.cs", "AgOpenWeb.Models/Configuration/SettingRules.cs",
              "AgOpenWeb.Models/Configuration/RollZeroRule.cs", "**/FieldNames.cs", "**/ControlLossGrace.cs",
              "AgOpenWeb.ViewModels/MainViewModel.SilentFaults.cs", "AgOpenWeb.ViewModels/MainViewModel.SettingsUnderAutoSteer.cs",
              "AgOpenWeb.ViewModels/MainViewModel.Guidance.cs", "AgOpenWeb.ViewModels/MainViewModel.Simulator.cs",
              "AgOpenWeb.ViewModels/MainViewModel.Commands.Wizards.cs", "AgOpenWeb.ViewModels/MainViewModel.SettingsRecovery.cs",
              "AgOpenWeb.Services/Ntrip/NtripSession.cs", "AgOpenWeb.Services/Ntrip/NtripFailover.cs",
              "AgOpenWeb.Services/Ntrip/NtripConnection.cs", "AgOpenWeb.Services/Ntrip/NtripSourcetable.cs",
              "AgOpenWeb.Services/Ntrip/ConnectionErrors.cs", "AgOpenWeb.Services/NtripConnectionTester.cs",
              "AgOpenWeb.Services/YouTurn/YouTurnStateMachine.cs", "AgOpenWeb.Services/YouTurn/PlannedDrive.cs",
              "AgOpenWeb.Services/YouTurn/YouTurnPathingService.cs", "AgOpenWeb.Services/YouTurn/TurnSpeed.cs",
              "AgOpenWeb.ViewModels/LineTune/*.cs", "AgOpenWeb.Services/Gps/DirectionCheck.cs")
# ... and in any file what is given to these, or is why AutoSteer went off.
HOST_CALL = re.compile(r"(?:\b(?:ReportFailure|ShowToast|ShowToastOrHold|TellOperator|StopAutoSteerForPlayback|StopGuidance\w*"
                       r"|ExistsMessage|Kickout|ShowConfirmationDialog|ShowErrorDialog|new DataQuality\.\w+)|(?:FailureReported|SensorKickout|NtripNoticeReported)\?\.Invoke"
                       r"|DataQuality\.\w+ \w+ (?:\{ get; \} )?= new|ToggleAutoSteerCommand\??\.Execute)\(|\b(?:disengageReason|jumpNotice|const string \w*(?:Reason|Message)) = "
                       r"|\bBugReportStatus = |\breturn (?:name \+ |(?=\"[A-Z][a-z]* [^\"]+\";))|\bstring (?:why|setNote|profileNote|text|at) = |\bDualHeadingOffTravelText\(double \w+\) =>")
NOT_SAID = re.compile(r"\bNote\(|_?log(?:ger)?\b[?.(]|_log\(|Exception\(|Debug\.Write|^\s*//|\[Obsolete|^\s*StatusMessage = ", re.I)


def cs_literal(src, i, inner):
    """The C# string that starts at src[i] ("…" or $"…") with its values as \0, and where it ends.
    The strings inside its values are added to `inner`."""
    interpolated = src[i] == "$"
    i += 2 if interpolated else 1
    out = []
    while src[i] != '"':
        c = src[i]
        if c == "\\":
            out.append({"n": "\n", "t": " "}.get(src[i + 1], src[i + 1]))
            i += 2
        elif interpolated and c in "{}" and src[i + 1] == c:
            out.append(c)
            i += 2
        elif interpolated and c == "{":
            depth, i = 1, i + 1
            while depth:
                if src[i] == '"' or src[i:i + 2] == '$"':
                    text, i = cs_literal(src, i, inner)
                    inner.append("\1" + text)  # a word put in a sentence: "right", "Normal"
                    continue
                depth += {"{": 1, "}": -1}.get(src[i], 0)
                i += 1
            out.append("\0")
        else:
            out.append(c)
            i += 1
    text = "".join(out)
    return (text if interpolated else re.sub(r"\{\d+(?::[^}]*)?\}", "\0", text)), i + 1


def cs_sentences(src, start, whole):
    """The strings from src[start] on, those joined with + as one, a value between them as \0: to the end of
    the file (whole), else to the end of the statement or of the call's arguments."""
    found, i, depth, parts = [], start, 0, None
    while i < len(src):
        if src[i:i + 2] == "//":
            i = src.find("\n", i) if "\n" in src[i:] else len(src)
        elif src[i] == "'" and re.match(r"'(?:\\.|[^'\\])'", src[i:]):
            i += 3 if src[i + 1] != "\\" else 4
        elif src[i] == '"' or src[i:i + 2] == '$"':
            text, i = cs_literal(src, i, found)
            before = parts or ""
            joined = re.match(r"\s*\+\s*(?!\s*\$?\")(?:[\w.!]+(?:\([^()\"]*\))?(?:\s*\+\s*)?)?", src[i:])
            parts = before + text
            if re.match(r"\s*\+\s*\$?\"", src[i:]):
                i += re.match(r"\s*\+\s*", src[i:]).end()
                continue
            if joined and joined.group(0).strip(" +\n\r\t"):
                parts += "\0"
                i += joined.end()
                if re.match(r"\$?\"", src[i:]) and joined.group(0).rstrip().endswith("+"):
                    continue
            found.append(parts)
            parts = None
        else:
            depth += {"(": 1, ")": -1}.get(src[i], 0)
            if not whole and (src[i] == ";" or depth < 0):
                break
            i += 1
    return found


def host_sentences():
    """What the host tells the operator in plain English, each line on its own, its values as {0}, {1} …"""
    found = set()

    def add(text):
        if re.fullmatch("\1[A-Za-z]{3,}", text):
            found.add(text[1:])
        for line in text.lstrip("\1").split("\n"):
            count = iter(range(99))
            line = re.sub("^\\s*(?:[.;] +|:(?=\0))", "", line)  # the rest of a sentence begun with a value
            key = norm(re.sub("\0", lambda _: "{%d}" % next(count), line))
            if len(re.findall(r"[^\W\d_]{2}", key)) >= 1 and " " in key and not re.search(r"^\[|\{[A-Z]", key):  # not a log line
                found.add(key)

    shared = ROOT / "Shared"
    whole = {f for pattern in HOST_FILES for f in shared.glob(pattern) if not {"bin", "obj"} & set(f.parts)}
    for cs in sorted(shared.rglob("*.cs")):
        if {"bin", "obj"} & set(cs.parts):
            continue
        src = cs.read_text(encoding="utf-8-sig")
        if cs in whole:
            said = "\n".join("" if NOT_SAID.search(line) else line for line in src.split("\n"))
            for text in cs_sentences(said, 0, True):
                add(text)
        for m in HOST_CALL.finditer(src):
            for text in cs_sentences(src, m.end(), False):
                add("\1" + text if "Kickout(" in m.group(0) else text)
    return found


def host_strings():
    """The templates of what the host tells the operator (OperatorText)."""
    found = host_sentences()
    for cs in sorted((ROOT / "Shared").rglob("*.cs")):
        if "/bin/" in cs.as_posix() or "/obj/" in cs.as_posix():
            continue
        for lit in HOST_TEXT.findall(cs.read_text(encoding="utf-8")):
            found.add(lit.replace('\\"', '"').replace("\\\\", "\\"))
    return found


def client_scripts():
    """The client's own scripts."""
    return sorted((WWW / "js").glob("*.js"))


def collect():
    html = HtmlStrings()
    html.feed((WWW / "index.html").read_text(encoding="utf-8"))
    strings = set(html.found)
    for script in client_scripts():
        strings |= js_strings(script.read_text(encoding="utf-8"))
    strings |= host_strings()
    return {s: s for s in sorted(strings, key=lambda s: (s.lower(), s))}


def main():
    text = json.dumps(collect(), ensure_ascii=False, indent=2) + "\n"
    if "--check" in sys.argv:
        if not OUT.exists() or OUT.read_text(encoding="utf-8") != text:
            print("i18n/en.json is out of date — run Tools/i18n-extract.py", file=sys.stderr)
            return 1
        return 0
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="utf-8")
    print(f"{OUT.relative_to(ROOT)}: {len(json.loads(text))} strings")
    return 0


if __name__ == "__main__":
    sys.exit(main())
