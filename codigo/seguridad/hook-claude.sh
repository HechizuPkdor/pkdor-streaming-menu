#!/bin/sh
# Hook de Claude Code (.claude/settings.json). Deja pasar al momento lo que no envía nada; el resto lo decide hook-claude.ps1.
cd "$(dirname "$0")/../.." || exit 2
if [ "$1" = inicio ]; then
    [ "$(git config core.hooksPath)" = .githooks ] && [ -s datos/privado.txt ] || echo 'AVISO: la revisión de privacidad no está activa en este PC. Antes de tocar nada, ejecuta: powershell -ExecutionPolicy Bypass -File codigo\seguridad\activar.ps1 y pide al usuario que rellene datos\privado.txt.'
    exit 0
fi
entrada=$(cat)
if [ "$1" = consola ]; then
    printf '%s' "$entrada" | grep -qiE 'git |gh |gh\.exe|curl|wget|iwr|irm|Invoke-(Web|Rest)|scp|sftp|ftp |rclone|hooksPath|no-verify' || exit 0
fi
printf '%s' "$entrada" | powershell.exe -NoProfile -ExecutionPolicy Bypass -File codigo/seguridad/hook-claude.ps1 || exit 2
