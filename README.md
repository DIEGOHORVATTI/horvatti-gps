# Horvatti GPS

A modified version of [AgOpenWeb](https://github.com/AgOpenGPS-Official/AgOpenWeb) with Horvatti's
name, logo, colours and start-up screen. AgOpenWeb is © AgOpenWeb Contributors, under the
[Apache License 2.0](LICENSE.md), as is this version. It is not made or supported by the AgOpenWeb
project, whose README follows the topology.

## Topologia

O programa roda inteiro no tablet do trator. Ele recebe a posição e envia os comandos pela rede local (UDP),
sem precisar de internet. A internet serve para baixar mapas e atualizações e, quando não há base própria,
para receber a correção RTK (NTRIP).

### Kit padrão (proposta, ainda em teste)

```mermaid
flowchart LR
  subgraph BASE["Base RTK na sede"]
    BA["Antena da base"] --> BM["Módulo GNSS u-blox"] --> BP["Raspberry Pi"]
    MET["Estação meteorológica (futuro)"] -.-> BP
  end

  subgraph TRATOR["Trator"]
    ANT["Antena no teto"] --> GNSS["Módulo GNSS RTK"]
    GNSS <-->|"posição e correção (serial)"| MCU["Teensy 4.1"]
    IMU["BNO085: inclinação"] --> MCU
    WAS["Sensor de ângulo da roda"] --> MCU
    MCU -->|"PWM"| DRV["Driver Cytron"] --> MOT["Motor DC no volante"]
    MCU -.->|"CAN (opção)"| VOL["Volante elétrico"]
    MCU -->|"MOSFETs"| SEC["Válvulas das seções"]
    MCU <-->|"cabo de rede (UDP)"| USB["Adaptador USB-C para rede, com carga"]
    USB <--> TAB["Tablet Android com o Horvatti GPS"]
    PWR["12 V com fusível e proteção"] --> MCU
    PWR --> DRV
    PWR --> USB
    EST["Botão de emergência"] -->|"corta a energia"| DRV
  end

  BP -.->|"correção RTK por LoRa"| MCU
  NET["Internet: Starlink ou 4G"] -.->|"mapas, atualizações e NTRIP (Wi-Fi)"| TAB
  CEL["Celular ou outro tablet"] <-.->|"mesma tela, pelo navegador"| TAB
```

Linha cheia é o caminho principal; tracejada é opcional ou sem fio.

### O caminho dos dados

```mermaid
sequenceDiagram
  participant G as Módulo GNSS
  participant T as Teensy
  participant A as Tablet (Horvatti GPS)
  participant M as Motor do volante
  A->>T: Correção RTK (porta 2233)
  T->>G: Correção RTK
  G->>T: Posição, 10 vezes por segundo
  T->>A: Posição e inclinação (porta 9999)
  A->>A: Calcula o desvio da linha
  A->>T: Ângulo desejado e seções (porta 8888)
  T->>M: Gira até o sensor da roda marcar o ângulo
  T->>A: Ângulo real da roda
```

### Evolução do hardware

| Projeto | Placa | Acionamento | Resultado |
|---|---|---|---|
| 1 | Arduino Nano | Válvulas ligadas direto | Lento |
| 2 | Arduino Nano | MOSFETs | Acionamento aprovado, mantido até hoje |
| 3 | Arduino Mega | MOSFETs | Não ficou bom |
| 4 (atual) | Teensy | MOSFETs, driver Cytron, volante por CAN | O melhor: resposta rápida |
| 5 (proposta) | Teensy 4.1 | O mesmo do 4 | Troca o tablet Windows por Android, ligado por adaptador de rede |

---

# AgOpenWeb

[![CI](https://github.com/AgOpenGPS-Official/AgOpenWeb/actions/workflows/build-and-release.yml/badge.svg?branch=develop)](https://github.com/AgOpenGPS-Official/AgOpenWeb/actions/workflows/build-and-release.yml)
[![Translation status](https://hosted.weblate.org/widget/agopengps/agopenweb/svg-badge.svg)](https://hosted.weblate.org/projects/agopengps/agopenweb/)

[![Beta build](https://img.shields.io/github/release-date-pre/AgOpenGPS-Official/AgOpenWeb?label=beta%20build&style=for-the-badge&color=brightgreen)](https://github.com/AgOpenGPS-Official/AgOpenWeb/releases/tag/beta)

> **🛠️ Contributing? Read [the rules for a pull request](CONTRIBUTING.md#before-you-open-a-pull-request) first.**
> A change starts as an issue the maintainers have accepted. The PR delivers the whole change and its own tests, and the author fixes what review finds.
> After Release 1, every PR also carries the report of a clean harness round, run in the author's fork ([how](Docs/HARNESS_ROUND.md)). A PR without one is not reviewed.

> **⬇️ Download the [Beta build](https://github.com/AgOpenGPS-Official/AgOpenWeb/releases/tag/beta). It is rebuilt from `develop` as fixes land and has all the latest fixes. Please install it, and check the problem still happens on it, before you open an issue.**

Cross-platform agricultural GPS guidance — a rewrite of [AgOpenGPS](https://github.com/farmerbriantee/AgOpenGPS) using HTML/JS, .NET 10, and C#. The UI is a web page served up by the backend host and shown in each platform's own web view.

## Download & run

Get the [**Beta**](../../releases/tag/beta) build. It is rebuilt from `develop` on demand and
daily when there are changes, and it is the build to use and report issues against. Everything is a self-contained app (no .NET install needed). Pick the set that matches how you'll run it — in
every mode the host also serves `http://<host>:5174` on the LAN, so cab phones/tablets connect
in a browser.

**🖥️ Desktop** — a window with the guidance UI (host runs in-process):

| OS | Download | Run |
|---|---|---|
| Windows x64 | `agopenweb-win-x64.zip` | run `AgOpenWeb.Desktop.exe` |
| macOS (Apple silicon) | `agopenweb-macos-arm64.dmg` | drag to Applications, launch (the first time: see below) |
| Linux x64 / arm64 | `agopenweb-launcher-linux-<arch>.tar.gz` | `./run.sh` |

**macOS, the first launch:** the app is not yet signed by Apple (notarized), so macOS refuses it
the first time ("cannot be verified"). Click **Done**, then open **System Settings → Privacy &
Security**, scroll down to the message about AgOpenWeb and click **Open Anyway**, then confirm with
your password. macOS asks once; after that the app opens as usual. Or, in Terminal:
`xattr -dr com.apple.quarantine /Applications/AgOpenWeb.app`. The same is needed after each new
download.

**🛰️ Headless** (Linux + Windows) — no window; UI in a browser at `http://<host>:5174`, auto-starts
on boot (for an in-cab mini-PC / SBC):

| OS | Download | Install |
|---|---|---|
| Linux x64 / arm64 | `agopenweb-linux-<arch>.tar.gz` | `sudo ./install.sh --from app` (systemd) |
| Windows x64 | `agopenweb-win-x64.zip` | `install-service.cmd` → Run as administrator (Windows Service) |

**📱 Mobile** — all-in-one (host + UI on the device):

| Device | Download | Install |
|---|---|---|
| Android | `agopenweb-android.apk` | sideload |

Each download's bundled `README` lists the prerequisites (e.g. the WebView2 Runtime on Windows,
WebKitGTK on Linux).

## Platforms

- Windows x64
- macOS x64 / ARM64
- Linux x64 / ARM64
- Android
- iOS (sideload)

## Tech stack

- **UI:** HTML/JS web client with CanvasKit (Skia WebAssembly); shown in WebView2 / WKWebView / WebKitGTK on desktop (Photino.NET), WKWebView on iOS, WebView on Android
- **Control brain:** `MainViewModel` with CommunityToolkit.Mvvm, driven by the web client
- **Runtime:** .NET 10
- **Architecture:** shared backend on every platform; the platform projects are thin web-view shells
- **Testing:** NUnit, NSubstitute

## Building from source

Prerequisites: .NET 10 SDK

```bash
# Desktop (Windows/macOS/Linux)
dotnet build Platforms/AgOpenWeb.Desktop
dotnet run --project Platforms/AgOpenWeb.Desktop

# Android
dotnet build Platforms/AgOpenWeb.Android

# Run tests
dotnet test
```

See [BUILD.md](BUILD.md) for platform-specific setup, and `deploy/{linux,windows,macos}/` for the
packaging scripts that produce the release bundles above.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for the architecture overview, feature list, and how to get
started.

To help translate the UI, no code is needed: join in on [Weblate](https://hosted.weblate.org/projects/agopengps/agopenweb/). See [Docs/TRANSLATIONS.md](Docs/TRANSLATIONS.md).

## License

[Apache License 2.0](LICENSE.md)
