# ☁ Nimbus

Ein schlankes, schön gestaltetes Dock für Windows 10/11: Milchglas-Look, angeheftete Apps, laufende Fenster, Uhr sowie Todos und Notizen. Läuft ohne Adminrechte, ohne Konto, ohne Telemetrie.

## Features

- **Schwebende Glas-Pills** statt flacher Leiste: Icon-Dock in der Mitte, Widgets links und rechts
- **Echter AppBar**: reserviert den Bildschirmrand oben oder unten, Fenster laufen nicht darunter
- **Dock:** angeheftete und laufende Apps in einem Dock, Punkt = läuft, Balken = aktiv. Klick startet, aktiviert oder minimiert. `.exe`/`.lnk` per Drag & Drop anheften, Rechtsklick zum Lösen/Anheften
- **Widgets:** Datum, Akku, CPU, RAM, Netzwerk-Durchsatz, Media-Player (Spotify, Browser, ... mit Zurück/Pause/Weiter), Uhr
- **Todos und Notizen** über den Wolken-Button, lokal gespeichert
- **Auto-Hide** bei Vollbild-Apps und Spielen
- **Einstellungs-App**: Zahnrad-Button, Rechtsklick → *Einstellungen…* oder `Nimbus.exe` ein zweites Mal starten. Akzentfarbe, Deckkraft, Rundung, Widgets an/aus, Uhr-Format, Position, Autostart, angeheftete Apps verwalten. Alles wirkt sofort.
- Rechtsklick auf die Leiste: Einstellungen, oben/unten andocken, beenden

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

- GPU-Auslastung, Lautstärke und WLAN-Widget
- Mehrere Monitore
- Autostart-Option, Themes und Akzentfarben

## Lizenz

MIT
