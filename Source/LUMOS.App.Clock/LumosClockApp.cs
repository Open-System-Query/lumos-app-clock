using System.Globalization;
using LUMOS.Sdk;
using LUMOS.UI;
using LUMOS.Core;

namespace LUMOS.App.Clock;

public sealed class LumosClockApp : ILumosApp
{
    private readonly ILumosAppContext _ctx;
    private readonly ILumosAudioPlayer _audio;
    private Int32 _clockTab = 1; // 0=Alarms, 1=World, 2=Stopwatch, 3=Timer
    private List<LumosAlarmItem> _alarms = [];
    private Boolean _alarmAddOpen;
    private Int32 _alarmDraftHour = 7;
    private Int32 _alarmDraftMin = 30;
    private Boolean _swRunning;
    private Int64 _swBaseMs;
    private Int64 _swAccumMs;
    private readonly List<String> _swLaps = [];
    private Int32 _timerTotalSec = 180;
    private Int32 _timerRemainSec = 180;
    private Boolean _timerRunning;
    private Int64 _timerLastTickMs;

    public LumosClockApp(ILumosAppContext ctx)
    {
        _ctx = ctx;
        _audio = ctx.Audio.CreatePlayer();
        _alarms = LumosAlarmStore.Load();
    }

    public String AppId => AppModule.Manifest.Id;
    public LumosAppManifest Manifest => AppModule.Manifest;
    public Boolean NeedsPeriodicTick => _swRunning || _timerRunning || _clockTab == 1;

    public void Tick()
    {
        if (!_timerRunning) return;
        Int64 now = Environment.TickCount64;
        if (now - _timerLastTickMs >= 1000)
        {
            Int32 secs = (Int32)((now - _timerLastTickMs) / 1000);
            _timerLastTickMs += secs * 1000L;
            _timerRemainSec = Math.Max(0, _timerRemainSec - secs);
            if (_timerRemainSec == 0)
            {
                _timerRunning = false;
                PlayOneShotChime();
            }
        }
    }

    public Boolean OnHardwareBack()
    {
        if (_alarmAddOpen) { _alarmAddOpen = false; return true; }
        return false;
    }

    public void Render(FramebufferCanvas fb, List<HitBox> hits, LiteTheme th, Int32 barH, Int32 navH)
    {
        fb.FillRect(0, 0, fb.Width, fb.Height, th.Bg);
        Int32 pad = LumuiChrome.PagePad(fb);
        Int32 fw = fb.Width - (pad * 2);

        if (_alarmAddOpen)
        {
            Int32 ay = LumuiChrome.DrawPageHeader(fb, hits, th, barH, "ALARM", "New alarm", LiteAction.ClockAlarmCancel, LumuiDesignTokens.Glyphs.ArrowLeft);
            Int32 cardH = fb.Sc(190);
            fb.FillRect(pad, ay, fw, cardH, th.Surface);
            fb.FillRect(pad, ay, fb.Sc(4), cardH, th.Accent);

            String hh = _alarmDraftHour.ToString("D2", CultureInfo.InvariantCulture);
            String mm = _alarmDraftMin.ToString("D2", CultureInfo.InvariantCulture);
            Int32 midX = fb.Width / 2;
            Int32 colGap = fb.Sc(26);
            Int32 stepW = fb.Sc(92);
            Int32 stepH = fb.Sc(40);
            Int32 leftX = midX - colGap - stepW;
            Int32 rightX = midX + colGap;

            LiteUiPrimitives.DrawIconButton(fb, hits, leftX, ay + fb.Sc(18), stepW, stepH, th.Surface2, th.Hairline, th.Ink, LumuiDesignTokens.Glyphs.ChevronUp, fb.Sc(14), 3, LiteAction.ClockAlarmAdjust, +60);
            LiteUiPrimitives.DrawIconButton(fb, hits, rightX, ay + fb.Sc(18), stepW, stepH, th.Surface2, th.Hairline, th.Ink, LumuiDesignTokens.Glyphs.ChevronUp, fb.Sc(14), 3, LiteAction.ClockAlarmAdjust, +5);

            Int32 htw = fb.MeasureText(hh, fb.Sc(46), 6);
            Int32 mtw = fb.MeasureText(mm, fb.Sc(46), 6);
            Int32 cw = fb.MeasureText(":", fb.Sc(44), 6);
            fb.DrawText(leftX + ((stepW - htw) / 2), ay + fb.Sc(114), hh, fb.Sc(46), 6, th.Ink, stepW);
            fb.DrawText(midX - (cw / 2), ay + fb.Sc(112), ":", fb.Sc(44), 6, th.InkAccent, cw + 8);
            fb.DrawText(rightX + ((stepW - mtw) / 2), ay + fb.Sc(114), mm, fb.Sc(46), 6, th.Ink, stepW);

            LiteUiPrimitives.DrawIconButton(fb, hits, leftX, ay + fb.Sc(134), stepW, stepH, th.Surface2, th.Hairline, th.Ink, LumuiDesignTokens.Glyphs.ChevronDown, fb.Sc(14), 3, LiteAction.ClockAlarmAdjust, -60);
            LiteUiPrimitives.DrawIconButton(fb, hits, rightX, ay + fb.Sc(134), stepW, stepH, th.Surface2, th.Hairline, th.Ink, LumuiDesignTokens.Glyphs.ChevronDown, fb.Sc(14), 3, LiteAction.ClockAlarmAdjust, -5);

            ReadOnlySpan<LumuiAppBarItem> bar =
            [
                new LumuiAppBarItem(LumuiDesignTokens.Glyphs.Close, "Cancel", LiteAction.ClockAlarmCancel),
                new LumuiAppBarItem(LumuiDesignTokens.Glyphs.Check, "Save", LiteAction.ClockAlarmSave, IsAccent: true)
            ];
            LumuiChrome.DrawBottomAppBar(fb, hits, th, navH, bar);
            return;
        }

        Int32 y = LumuiChrome.DrawPageHeader(fb, hits, th, barH, "TIME", "Clock");
        y = LumuiChrome.DrawPivotHeader(fb, hits, th, y, ["Alarms", "World", "Stopwatch", "Timer"], _clockTab, LiteAction.ClockTab);

        if (_clockTab == 0)
        {
            Int32 appBarH = LumuiChrome.AppBarHeight(fb);
            Int32 listBot = fb.Height - navH - appBarH - fb.Sc(8);
            if (_alarms.Count == 0)
            {
                LumuiChrome.DrawEmptyState(fb, hits, th, y, listBot, LumuiDesignTokens.Glyphs.Bell, "No alarms");
            }
            else
            {
                Int32 rh = fb.Sc(64);
                for (Int32 i = 0; i < _alarms.Count && y + rh <= listBot; i++)
                {
                    LumosAlarmItem al = _alarms[i];
                    String tm = $"{al.Hour:D2}:{al.Minute:D2}";
                    LiteUiPrimitives.DrawToggleRow(fb, hits, th, pad, y, fw - fb.Sc(46), rh, tm, al.Label, al.Enabled, LiteAction.ClockAlarmToggle, i);
                    LiteUiPrimitives.DrawIconButton(fb, hits, pad + fw - fb.Sc(40), y, fb.Sc(40), rh, th.Surface, th.Hairline, th.Ink2, LumuiDesignTokens.Glyphs.Trash, fb.Sc(13), 3, LiteAction.ClockAlarmDelete, i);
                    y += rh + fb.Sc(7);
                }
            }

            ReadOnlySpan<LumuiAppBarItem> bar =
            [
                new LumuiAppBarItem(LumuiDesignTokens.Glyphs.Plus, "Add alarm", LiteAction.ClockAlarmOpenAdd, IsAccent: true)
            ];
            LumuiChrome.DrawBottomAppBar(fb, hits, th, navH, bar);
        }
        else if (_clockTab == 1)
        {
            DateTime now = LumosClockSettings.GetLocalNow();
            fb.FillRect(pad, y, fw, fb.Sc(128), th.Surface);
            fb.FillRect(pad, y, fb.Sc(4), fb.Sc(128), th.Accent);
            fb.DrawText(pad + fb.Sc(18), y + fb.Sc(70), LumosClockSettings.FormatTimeWithSeconds(now), fb.Sc(44), 6, th.Ink, fw - fb.Sc(36));
            fb.DrawText(pad + fb.Sc(18), y + fb.Sc(104), LumosClockSettings.FormatDate(now), fb.Sc(15), 2, th.InkAccent, fw - fb.Sc(36));
            y += fb.Sc(146);

            fb.DrawText(pad, y + fb.Sc(12), "WORLD CLOCK", fb.Sc(10), 1, th.InkAccent, fw);
            y += fb.Sc(22);

            DateTime utc = DateTime.UtcNow.AddMinutes(LumosClockSettings.ManualOffsetMinutes);
            (String City, Int32 OffsetH)[] zones = [("Amsterdam", 1), ("London", 0), ("New York", -5), ("Tokyo", 9)];
            Int32 rh = fb.Sc(54);
            for (Int32 i = 0; i < zones.Length; i++)
            {
                DateTime zt = utc.AddHours(zones[i].OffsetH);
                String tzLbl = zones[i].OffsetH == 0 ? "UTC" : (zones[i].OffsetH > 0 ? $"UTC+{zones[i].OffsetH}" : $"UTC-{Math.Abs(zones[i].OffsetH)}");
                fb.FillRect(pad, y, fw, rh, th.Surface);
                fb.DrawText(pad + fb.Sc(14), y + fb.Sc(24), zones[i].City, fb.Sc(14.5f), 1, th.Ink, fb.Sc(170));
                fb.DrawText(pad + fb.Sc(14), y + fb.Sc(43), tzLbl, fb.Sc(11), 0, th.Ink2, fb.Sc(100));
                String zStr = LumosClockSettings.FormatTime(zt);
                Int32 zw = fb.MeasureText(zStr, fb.Sc(22), 6);
                fb.DrawText(pad + fw - zw - fb.Sc(14), y + fb.Sc(35), zStr, fb.Sc(22), 6, th.Ink, zw + 8);
                y += rh + fb.Sc(7);
            }
        }
        else if (_clockTab == 2)
        {
            Int64 ms = _swAccumMs + (_swRunning ? (Environment.TickCount64 - _swBaseMs) : 0);
            String swStr = $"{ms / 60000:D2}:{(ms / 1000) % 60:D2}.{(ms / 10) % 100:D2}";
            fb.FillRect(pad, y, fw, fb.Sc(124), th.Surface);
            fb.FillRect(pad, y, fb.Sc(4), fb.Sc(124), th.Accent);
            fb.DrawText(pad + fb.Sc(18), y + fb.Sc(80), swStr, fb.Sc(46), 6, th.Ink, fw - fb.Sc(36));
            y += fb.Sc(138);

            Int32 appBarH = LumuiChrome.AppBarHeight(fb);
            Int32 listBot = fb.Height - navH - appBarH - fb.Sc(8);
            for (Int32 i = _swLaps.Count - 1; i >= 0 && y + fb.Sc(36) <= listBot; i--)
            {
                fb.FillRect(pad, y, fw, fb.Sc(34), th.Surface);
                fb.DrawText(pad + fb.Sc(14), y + fb.Sc(22), $"Lap {i + 1}", fb.Sc(12), 1, th.Ink2, fb.Sc(90));
                Int32 lw = fb.MeasureText(_swLaps[i], fb.Sc(13), 1);
                fb.DrawText(pad + fw - lw - fb.Sc(14), y + fb.Sc(22), _swLaps[i], fb.Sc(13), 1, th.Ink, lw + 8);
                y += fb.Sc(40);
            }

            ReadOnlySpan<LumuiAppBarItem> bar =
            [
                new LumuiAppBarItem(_swRunning ? LumuiDesignTokens.Glyphs.Pause : LumuiDesignTokens.Glyphs.Play, _swRunning ? "Pause" : "Start", LiteAction.ClockSwStartStop, IsAccent: !_swRunning, IsDanger: _swRunning),
                new LumuiAppBarItem(LumuiDesignTokens.Glyphs.Flag, "Lap", LiteAction.ClockSwLap, IsDisabled: !_swRunning),
                new LumuiAppBarItem(LumuiDesignTokens.Glyphs.Refresh, "Reset", LiteAction.ClockSwReset)
            ];
            LumuiChrome.DrawBottomAppBar(fb, hits, th, navH, bar);
        }
        else
        {
            String tmStr = $"{_timerRemainSec / 60:D2}:{_timerRemainSec % 60:D2}";
            fb.FillRect(pad, y, fw, fb.Sc(130), th.Surface);
            fb.FillRect(pad, y, fb.Sc(4), fb.Sc(130), th.Accent);
            fb.DrawText(pad + fb.Sc(18), y + fb.Sc(82), tmStr, fb.Sc(48), 6, th.Ink, fw - fb.Sc(36));
            Int32 barW = fw - fb.Sc(36);
            Int32 fillW = (barW * _timerRemainSec) / Math.Max(1, _timerTotalSec);
            fb.FillRect(pad + fb.Sc(18), y + fb.Sc(108), barW, fb.Sc(4), th.Surface2);
            fb.FillRect(pad + fb.Sc(18), y + fb.Sc(108), fillW, fb.Sc(4), th.Accent);
            y += fb.Sc(146);

            fb.DrawText(pad, y + fb.Sc(12), "PRESETS", fb.Sc(10), 1, th.InkAccent, fw);
            y += fb.Sc(22);

            (String Label, Int32 Sec)[] presets = [("1m", 60), ("3m", 180), ("5m", 300), ("10m", 600)];
            Int32 gap = fb.Sc(8);
            Int32 pw = (fw - (gap * 3)) / 4;
            for (Int32 i = 0; i < presets.Length; i++)
            {
                Boolean sel = _timerTotalSec == presets[i].Sec;
                LiteUiPrimitives.DrawButton(fb, hits, pad + (i * (pw + gap)), y, pw, fb.Sc(42), sel ? th.Accent : th.Surface, sel ? 0U : th.Hairline, sel ? FramebufferCanvas.Hex(0xFFFFFF) : th.Ink, presets[i].Label, fb.Sc(13), 1, LiteAction.ClockTimerPreset, presets[i].Sec);
            }

            ReadOnlySpan<LumuiAppBarItem> bar =
            [
                new LumuiAppBarItem(_timerRunning ? LumuiDesignTokens.Glyphs.Pause : LumuiDesignTokens.Glyphs.Play, _timerRunning ? "Pause" : "Start", LiteAction.ClockTimerStartStop, IsAccent: !_timerRunning, IsDanger: _timerRunning),
                new LumuiAppBarItem(LumuiDesignTokens.Glyphs.Refresh, "Reset", LiteAction.ClockTimerReset)
            ];
            LumuiChrome.DrawBottomAppBar(fb, hits, th, navH, bar);
        }
    }

    public Boolean HandleAction(HitBox hit, Int32 tapX = 0, Int32 tapY = 0)
    {
        _ = tapX;
        _ = tapY;
        switch (hit.Action)
        {
            case LiteAction.SettingsTab:
                _clockTab = Math.Clamp(hit.Param, 0, 3);
                _alarmAddOpen = false;
                return true;
            case LiteAction.ClockTab:
                _clockTab = Math.Clamp(hit.Param, 0, 3);
                return true;
            case LiteAction.ClockAlarmToggle:
                if (hit.Param >= 0 && hit.Param < _alarms.Count)
                {
                    LumosAlarmItem cur = _alarms[hit.Param];
                    _alarms[hit.Param] = cur with { Enabled = !cur.Enabled };
                    LumosAlarmStore.Save(_alarms);
                }
                return true;
            case LiteAction.ClockAlarmOpenAdd:
                _alarmDraftHour = 7; _alarmDraftMin = 30; _alarmAddOpen = true;
                return true;
            case LiteAction.ClockAlarmAdjust:
            {
                Int32 total = ((_alarmDraftHour * 60) + _alarmDraftMin + hit.Param + 1440) % 1440;
                _alarmDraftHour = total / 60;
                _alarmDraftMin = total % 60;
                return true;
            }
            case LiteAction.ClockAlarmSave:
                _alarms.Add(new LumosAlarmItem($"al-{Environment.TickCount64}", _alarmDraftHour, _alarmDraftMin, "Alarm", true));
                LumosAlarmStore.Save(_alarms);
                _alarmAddOpen = false;
                return true;
            case LiteAction.ClockAlarmCancel:
                _alarmAddOpen = false;
                return true;
            case LiteAction.ClockAlarmDelete:
                if (hit.Param >= 0 && hit.Param < _alarms.Count)
                {
                    _alarms.RemoveAt(hit.Param);
                    LumosAlarmStore.Save(_alarms);
                }
                return true;
            case LiteAction.ClockSwStartStop:
                if (_swRunning) { _swAccumMs += Environment.TickCount64 - _swBaseMs; _swRunning = false; }
                else { _swBaseMs = Environment.TickCount64; _swRunning = true; }
                return true;
            case LiteAction.ClockSwLap:
                if (_swRunning)
                {
                    Int64 ms = _swAccumMs + (Environment.TickCount64 - _swBaseMs);
                    _swLaps.Add($"{ms / 60000:D2}:{(ms / 1000) % 60:D2}.{(ms / 10) % 100:D2}");
                }
                return true;
            case LiteAction.ClockSwReset:
                _swRunning = false; _swAccumMs = 0; _swLaps.Clear();
                return true;
            case LiteAction.ClockTimerPreset:
                _timerRunning = false; _timerTotalSec = hit.Param; _timerRemainSec = hit.Param;
                return true;
            case LiteAction.ClockTimerStartStop:
                if (_timerRemainSec <= 0) _timerRemainSec = _timerTotalSec;
                _timerRunning = !_timerRunning; _timerLastTickMs = Environment.TickCount64;
                return true;
            case LiteAction.ClockTimerReset:
                _timerRunning = false; _timerRemainSec = _timerTotalSec;
                return true;
            default:
                return false;
        }
    }

    private void PlayOneShotChime()
    {
        if (!_ctx.System.Permissions.IsGranted(AppId, LumosPermission.HardwareAudio)) return;
        const String chime = "/opt/lumos/media/Horizon.wav";
        if (File.Exists(chime)) _audio.StartWav(chime, () => _ctx.Audio.VolumePercent);
    }

    public void Dispose()
    {
        _audio.Stop();
        _audio.Dispose();
    }
}
