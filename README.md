# ☁ Nimbus

Ein schlankes, schön gestaltetes Dock für Windows 10/11: Milchglas-Look, angeheftete Apps, laufende Fenster, Uhr sowie Todos und Notizen. Läuft ohne Adminrechte, ohne Konto, ohne Telemetrie.

## Features

- **Echter AppBar**: reserviert den Bildschirmrand oben oder unten, Fenster laufen nicht darunter
- **Acrylic-Milchglas** mit abgerundeten Buttons und weichen Hover-/Klick-Effekten
- **Angeheftete Apps**: `.exe`/`.lnk` per Drag & Drop auf die Leiste ziehen, Rechtsklick zum Lösen
- **Laufende Fenster** mit Icon, Titel und Aktiv-Markierung; Klick aktiviert oder minimiert
- **Uhr und Datum**
- **Todos und Notizen** (Wolken-Button links), lokal gespeichert
- **Auto-Hide** bei Vollbild-Apps und Spielen
- Rechtsklick auf die Leiste: oben/unten andocken, beenden

## Installieren

Unter **Releases** (oder Actions → Artifacts) `Nimbus.exe` laden. Benötigt die [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).

Tipp: Die Windows-Taskbar in den Einstellungen auf *automatisch ausblenden* stellen, dann liegt Nimbus am Rand allein.

## Selbst bauen

```bash
dotnet run
# oder
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

## Konfiguration

Gespeichert in `%AppData%\Nimbus\config.json` (Position, angeheftete Apps, Todos, Notizen).

## Roadmap

- Media-Widget (Now Playing)
- Systemstatus-Widgets (CPU/RAM/Akku)
- Mehrere Monitore
- Autostart-Option, Themes und Akzentfarben

## Lizenz

MIT
