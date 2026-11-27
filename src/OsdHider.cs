using System;
using System.Runtime.InteropServices;
using static HideVolumeOverlay.Native;

namespace HideVolumeOverlay;

/// <summary>
/// Keeps the shell's volume OSD window minimized. Explorer keeps showing/hiding that window on every
/// volume key press, but a minimized window is never drawn, so nothing reaches the screen and
/// fullscreen/HDR apps keep their direct presentation path.
///
/// The OSD window is created lazily by Explorer on the first volume change and then reused for the
/// lifetime of the Explorer process. While it is hidden it has no child windows, so it is identified by
/// class + empty title + extended style only:
///   Win11: XamlExplorerHostIslandWindow, ex-style NOACTIVATE|TOPMOST|TOOLWINDOW, not LAYERED/TRANSPARENT.
///          (Explorer also spawns short-lived XamlExplorerHostIslandWindows with a
///           DesktopWindowContentBridge child, LAYERED|TRANSPARENT and no NOACTIVATE. Those are not the
///           OSD, and the old detection matched them. Alt+Tab's host has a title and no NOACTIVATE.)
///   Win10: NativeHWNDHost with a DirectUIHWND child.
/// </summary>
internal static unsafe class OsdHider
{
	const string Win11HostClass = "XamlExplorerHostIslandWindow";
	const string Win10HostClass = "NativeHWNDHost";
	const string Win10ChildClass = "DirectUIHWND";

	const int Win11RequiredEx = WS_EX_NOACTIVATE | WS_EX_TOPMOST | WS_EX_TOOLWINDOW;
	const int Win11ForbiddenEx = WS_EX_LAYERED | WS_EX_TRANSPARENT;

	static readonly bool IsWin11 = Environment.OSVersion.Version.Build >= 22000;
	static string HostClass => IsWin11 ? Win11HostClass : Win10HostClass;

	static bool _enabled;
	static uint _explorerPid;
	static nint _hookShow;
	static nint _hookRestore;

	public static bool Enabled => _enabled;

	/// <summary>Turns hiding on or off. Returns false when hiding is on but no OSD window exists yet.</summary>
	public static bool SetEnabled(bool enabled)
	{
		_enabled = enabled;

		if (enabled)
		{
			EnsureHooks();
			return ForEachOsd(&Minimize) > 0;
		}

		// No reason to receive events while disabled
		RemoveHooks();
		ForEachOsd(&Restore);
		return true;
	}

	/// <summary>Explorer restarted: the old OSD window and process are gone. Re-target the hooks.</summary>
	public static bool OnExplorerRestarted()
	{
		RemoveHooks();
		return SetEnabled(_enabled);
	}

	/// <summary>Restores the OSD and releases hooks. Used on exit.</summary>
	public static void Shutdown()
	{
		if (_enabled)
			SetEnabled(false);
	}

	/// <summary>True when an OSD window currently exists (in any state).</summary>
	public static bool OsdExists() => ForEachOsd(null) > 0;

	/// <summary>
	/// Makes Explorer create the OSD window by sending one Mute key press (down + up).
	/// Called twice by the host with a short gap, so the mute state ends up unchanged and the
	/// volume level is never touched.
	/// </summary>
	public static void SendMuteKey()
	{
		INPUT* inputs = stackalloc INPUT[2];
		inputs[0] = default;
		inputs[0].type = INPUT_KEYBOARD;
		inputs[0].u.ki.wVk = VK_VOLUME_MUTE;
		inputs[1] = inputs[0];
		inputs[1].u.ki.dwFlags = KEYEVENTF_KEYUP;
		SendInput(2, inputs, sizeof(INPUT));
	}

	/// <summary>True when a fullscreen app (game, video, presentation) is in front.</summary>
	public static bool FullscreenAppRunning()
	{
		int state;
		if (SHQueryUserNotificationState(&state) != 0)
			return false;
		return state is QUNS_BUSY or QUNS_RUNNING_D3D_FULL_SCREEN or QUNS_PRESENTATION_MODE;
	}

	// ---------------------------------------------------------------------------------------------

	static int ForEachOsd(delegate*<nint, void> action)
	{
		int count = 0;
		nint hwnd = 0;

		// "" (not null) as title: matches only windows with an empty title
		while ((hwnd = FindWindowExW(0, hwnd, HostClass, "")) != 0)
		{
			if (!IsOsdWindow(hwnd, classChecked: true))
				continue;

			count++;

			if (action != null)
				action(hwnd);
		}

		return count;
	}

	static bool IsOsdWindow(nint hwnd, bool classChecked)
	{
		if (!classChecked)
		{
			char* buf = stackalloc char[32];
			int len = GetClassNameW(hwnd, buf, 32);
			if (!new ReadOnlySpan<char>(buf, len).SequenceEqual(HostClass))
				return false;

			if (GetWindowTextLengthW(hwnd) != 0)
				return false;
		}

		if (_explorerPid != 0)
		{
			uint pid;
			GetWindowThreadProcessId(hwnd, &pid);
			if (pid != _explorerPid)
				return false;
		}

		if (IsWin11)
		{
			int ex = (int)GetWindowLongPtrW(hwnd, GWL_EXSTYLE);
			return (ex & Win11RequiredEx) == Win11RequiredEx && (ex & Win11ForbiddenEx) == 0;
		}

		return FindWindowExW(hwnd, 0, Win10ChildClass, "") != 0;
	}

	static void Minimize(nint hwnd)
	{
		// Empty window region first. Minimizing alone isn't enough: Explorer keeps the minimized OSD at its
		// on-screen spot and shows/hides/animates it on every key press. That visible always-on-top window
		// over a fullscreen app knocks it off direct presentation, which shows as black blinks in HDR.
		// With an empty region the window has no area left to compose. Explorer moves the window around
		// but never resets its region.
		nint rgn = CreateRectRgn(0, 0, 0, 0);
		if (rgn != 0 && SetWindowRgn(hwnd, rgn, 0) == 0)
			DeleteObject(rgn);

		// SW_SHOWMINNOACTIVE, not SW_MINIMIZE: SW_MINIMIZE activates the next window in z-order,
		// which can steal focus from a fullscreen game.
		if (IsIconic(hwnd) == 0)
			ShowWindow(hwnd, SW_SHOWMINNOACTIVE);
	}

	static void Restore(nint hwnd)
	{
		SetWindowRgn(hwnd, 0, 0);

		// Un-minimize, then hand it back hidden, which is the state Explorer expects between OSD showings.
		if (IsIconic(hwnd) != 0)
		{
			ShowWindow(hwnd, SW_RESTORE);
			ShowWindow(hwnd, SW_HIDE);
		}
	}

	// ---- WinEvent hooks (out-of-context: no DLL injection, no input-path hooks) ----

	static void EnsureHooks()
	{
		if (_hookShow != 0)
			return;

		_explorerPid = GetExplorerPid();

		// Scoped to Explorer's process. If Explorer isn't up yet (pid 0), hook all processes;
		// TaskbarCreated will re-target once it is.
		const uint flags = WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS;
		_hookShow = SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, 0, &OnWinEvent, _explorerPid, 0, flags);
		_hookRestore = SetWinEventHook(EVENT_SYSTEM_MINIMIZEEND, EVENT_SYSTEM_MINIMIZEEND, 0, &OnWinEvent, _explorerPid, 0, flags);
	}

	static void RemoveHooks()
	{
		if (_hookShow != 0) UnhookWinEvent(_hookShow);
		if (_hookRestore != 0) UnhookWinEvent(_hookRestore);
		_hookShow = _hookRestore = 0;
		_explorerPid = 0;
	}

	static uint GetExplorerPid()
	{
		nint shell = GetShellWindow();
		if (shell == 0)
			shell = FindWindowW("Shell_TrayWnd", null);
		if (shell == 0)
			return 0;

		uint pid;
		GetWindowThreadProcessId(shell, &pid);
		return pid;
	}

	/// <summary>
	/// Safety net: the OSD was shown un-minimized (first creation, or something restored it).
	/// Explorer keeps firing SHOW for the minimized OSD on every key press, so those are filtered out
	/// by IsIconic before any string work.
	/// </summary>
	[UnmanagedCallersOnly]
	static void OnWinEvent(nint hook, uint ev, nint hwnd, int idObject, int idChild, uint thread, uint time)
	{
		if (!_enabled || hwnd == 0 || idObject != OBJID_WINDOW || idChild != CHILDID_SELF)
			return;

		if (IsIconic(hwnd) != 0)
			return;

		if (IsOsdWindow(hwnd, classChecked: false))
			Minimize(hwnd);
	}
}
