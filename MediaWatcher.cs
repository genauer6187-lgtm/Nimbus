using System;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace Nimbus;

/// <summary>Liest den aktuell spielenden Titel (Spotify, Browser, ...) über die Windows-Mediensteuerung.</summary>
sealed class MediaWatcher
{
    GlobalSystemMediaTransportControlsSessionManager? mgr;
    bool busy;

    public bool Available { get; private set; }
    public bool Playing { get; private set; }
    public string Title { get; private set; } = "";
    public string Artist { get; private set; } = "";

    public async Task UpdateAsync()
    {
        if (busy) return;
        busy = true;
        try
        {
            mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var s = mgr.GetCurrentSession();
            if (s == null) { Available = false; return; }
            var p = await s.TryGetMediaPropertiesAsync();
            Title = p.Title ?? ""; Artist = p.Artist ?? "";
            Playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            Available = !string.IsNullOrWhiteSpace(Title);
        }
        catch { Available = false; }
        finally { busy = false; }
    }

    public async Task PrevAsync() { try { var s = mgr?.GetCurrentSession(); if (s != null) await s.TrySkipPreviousAsync(); } catch { } }
    public async Task NextAsync() { try { var s = mgr?.GetCurrentSession(); if (s != null) await s.TrySkipNextAsync(); } catch { } }
    public async Task ToggleAsync() { try { var s = mgr?.GetCurrentSession(); if (s != null) await s.TryTogglePlayPauseAsync(); } catch { } }
}
