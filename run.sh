#!/usr/bin/env bash
# AgOpenWeb
# Copyright (C) 2024-2026 AgOpenWeb Contributors
# SPDX-License-Identifier: Apache-2.0
#
# Compila o que está nesta pasta e abre o Horvatti GPS no navegador. Ctrl+C encerra.
set -euo pipefail
cd "$(dirname "$0")"
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
command -v dotnet >/dev/null || { echo "Falta o .NET 10: https://dotnet.microsoft.com/download/dotnet/10.0"; exit 1; }
url=http://localhost:5174
if curl -fso /dev/null "$url"; then echo "Já tem um Horvatti GPS aberto em $url. Encerre-o antes, para ver a versão nova."; exit 1; fi
app=Platforms/AgOpenWeb.Desktop/AgOpenWeb.Desktop.csproj
echo "Compilando... (até uns 3 minutos na primeira vez, menos de 1 nas outras)"
# Só os erros na tela, e nenhum ajudante do compilador ligado depois (ele segue usando o processador).
nice dotnet build "$app" -m:3 -v q -nologo -clp:ErrorsOnly -nodeReuse:false -p:UseSharedCompilation=false
echo "Pronto. Abrindo $url (Ctrl+C aqui encerra)"
if [ -z "${SEM_NAVEGADOR:-}" ]; then
  ( for _ in $(seq 60); do curl -fso /dev/null "$url" && { xdg-open "$url"; break; }; sleep 0.5; done ) >/dev/null 2>&1 &
fi
exec nice dotnet run --no-build --project "$app" -- --headless "$@"
