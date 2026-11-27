using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using static HideVolumeOverlay.Native;

namespace HideVolumeOverlay;

/// <summary>
/// One switch: installed = running + hiding + starts with Windows; uninstalled = nothing left behind.
/// Double-clicking the exe flips between the two.
/// </summary>
internal enum Command
{
	None,       // no args (double-click): uninstall if running, otherwise install
	Install,    // install and start; never uninstalls
	Uninstall,  // remove startup entry, stop, restore the OSD
	Startup,    // used by the startup entry: just start
	Help,
}

internal static unsafe class Program
{
	const string MutexName = @"Local\HideVolumeOverlay.{30CE823C-E624-47DA-90BB-6E4110ABFBDE}";
	const string HostClassName = "HideVolumeOverlay.Host";
	const string AppName = "HideVolumeOverlay";

	const uint WM_APP_EXIT = WM_APP + 1;

	const nuint TimerPrime = 1;      // first Mute press
	const nuint TimerPrimeUndo = 2;  // second Mute press (restores mute state)

	const uint PrimeDelayStartupMs = 500;
	const uint PrimeDelayExplorerRestartMs = 3000; // Explorer needs a moment before it can show the OSD
	const uint PrimeUndoDelayMs = 150;

	const string Usage =
		"HideVolumeOverlay [option]\n\n" +
		"(none)\tInstall (hide the volume overlay, start with Windows).\n\tIf already installed and running: uninstall.\n" +
		"-install\tInstall and start (never uninstalls)\n" +
		"-uninstall\tStop, remove from Windows startup, restore the volume overlay\n" +
		"-startup\tJust start (used by the Windows startup entry)";

	static nint _hwnd;
	static uint _taskbarCreatedMsg;

	static int Main(string[] args)
	{
		Command cmd = Parse(args);

		if (cmd == Command.Help)
		{
			MessageBoxW(0, Usage, AppName, MB_OK | MB_ICONINFORMATION);
			return 0;
		}

		using var mutex = new Mutex(true, MutexName, out bool createdNew);
		bool running = !createdNew;

		if (cmd == Command.None)
			cmd = running ? Command.Uninstall : Command.Install;

		switch (cmd)
		{
			case Command.Uninstall:
				Config.SetAutostart(false);
				if (running)
					StopRunningInstance();        // it restores the OSD on its way out
				else
					OsdHider.SetEnabled(false);   // a killed instance may have left the OSD hidden
				PlaySystemSound("DeviceDisconnect");
				return 0;

			case Command.Install:
				// Also re-points the entry if the exe was moved. A startup entry the user disabled in
				// Task Manager stays disabled; Windows stores that separately.
				Config.SetAutostart(true);
				if (running)
					return 0;

				// Start the resident copy as its own process and play the sound from this short-lived one,
				// so the resident process never loads the audio stack or shows up in the volume mixer.
				mutex.Dispose();
				Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "-startup") { UseShellExecute = false });
				PlaySystemSound("DeviceConnect");
				return 0;
		}

		if (running)
			return 0;

		return RunHost();
	}

	/// <summary>
	/// Plays a sound from the user's Windows sound scheme, synchronously because this process exits right after.
	/// Silent if the scheme has no sound for it (SND_NODEFAULT: no fallback beep).
	/// </summary>
	static void PlaySystemSound(string alias) => PlaySoundW(alias, 0, SND_ALIAS | SND_NODEFAULT | SND_SYNC);

	static Command Parse(string[] args)
	{
		if (args.Length == 0)
			return Command.None;
		if (args.Length > 1)
			return Command.Help;

		return args[0].TrimStart('-', '/').ToLowerInvariant() switch
		{
			"install" => Command.Install,
			"uninstall" => Command.Uninstall,
			"startup" => Command.Startup,
			_ => Command.Help,
		};
	}

	static void StopRunningInstance()
	{
		// The other instance may still be creating its window right after it took the mutex.
		for (int i = 0; i < 30; i++)
		{
			nint hwnd = FindWindowW(HostClassName, null);
			if (hwnd != 0)
			{
				PostMessageW(hwnd, WM_APP_EXIT, 0, 0);
				return;
			}
			Thread.Sleep(100);
		}
	}

	// ---- resident part ----

	static int RunHost()
	{
		nint hInstance = GetModuleHandleW(null);

		fixed (char* className = HostClassName)
		{
			var wc = new WNDCLASSEXW
			{
				cbSize = (uint)sizeof(WNDCLASSEXW),
				lpfnWndProc = &WndProc,
				hInstance = hInstance,
				lpszClassName = className,
			};

			if (RegisterClassExW(&wc) == 0)
				return Marshal.GetLastPInvokeError();
		}

		// Hidden top-level window (not message-only): only top-level windows receive the
		// TaskbarCreated broadcast that tells us Explorer restarted.
		_hwnd = CreateWindowExW(WS_EX_TOOLWINDOW, HostClassName, AppName, WS_POPUP, 0, 0, 0, 0, 0, 0, hInstance, 0);
		if (_hwnd == 0)
			return Marshal.GetLastPInvokeError();

		_taskbarCreatedMsg = RegisterWindowMessageW("TaskbarCreated");

		// Let messages through even if one side runs elevated
		ChangeWindowMessageFilterEx(_hwnd, _taskbarCreatedMsg, MSGFLT_ALLOW, 0);
		ChangeWindowMessageFilterEx(_hwnd, WM_APP_EXIT, MSGFLT_ALLOW, 0);

		// If the OSD window doesn't exist yet, schedule creating it.
		if (!OsdHider.SetEnabled(true))
			SetTimer(_hwnd, TimerPrime, PrimeDelayStartupMs, 0);

		MSG msg;
		while (GetMessageW(&msg, 0, 0, 0) > 0)
			DispatchMessageW(&msg);

		return 0;
	}

	[UnmanagedCallersOnly]
	static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
	{
		if (msg == WM_APP_EXIT)
		{
			DestroyWindow(hwnd);
			return 0;
		}

		if (msg == _taskbarCreatedMsg && _taskbarCreatedMsg != 0)
		{
			KillTimer(hwnd, TimerPrime);
			if (!OsdHider.OnExplorerRestarted())
				SetTimer(hwnd, TimerPrime, PrimeDelayExplorerRestartMs, 0);
			return 0;
		}

		switch (msg)
		{
			case WM_TIMER:
				OnTimer(hwnd, (nuint)wParam);
				return 0;

			case WM_ENDSESSION:
				// Logging off / shutting down: Explorer goes away too, nothing to restore.
				return 0;

			case WM_DESTROY:
				OsdHider.Shutdown();
				PostQuitMessage(0);
				return 0;
		}

		return DefWindowProcW(hwnd, msg, wParam, lParam);
	}

	static void OnTimer(nint hwnd, nuint id)
	{
		KillTimer(hwnd, id);

		if (id == TimerPrime)
		{
			// Create the OSD window now, while the user is (most likely) at the desktop, so it is
			// already minimized before any game starts. Skipped while a fullscreen app runs: the
			// WinEvent hook then minimizes the OSD the moment it first appears.
			if (!OsdHider.Enabled || OsdHider.OsdExists() || OsdHider.FullscreenAppRunning())
				return;

			OsdHider.SendMuteKey();
			SetTimer(hwnd, TimerPrimeUndo, PrimeUndoDelayMs, 0);
		}
		else if (id == TimerPrimeUndo)
		{
			OsdHider.SendMuteKey();
		}
	}
}
