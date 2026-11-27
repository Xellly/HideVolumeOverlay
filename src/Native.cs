using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: DisableRuntimeMarshalling]

namespace HideVolumeOverlay;

/// <summary>Win32 interop. BOOL is returned as int (0 = FALSE) to keep every signature blittable.</summary>
internal static unsafe partial class Native
{
	// Window messages
	public const uint WM_DESTROY = 0x0002;
	public const uint WM_ENDSESSION = 0x0016;
	public const uint WM_TIMER = 0x0113;
	public const uint WM_APP = 0x8000;

	// Window styles
	public const uint WS_POPUP = 0x80000000;
	public const int WS_EX_TOPMOST = 0x00000008;
	public const int WS_EX_TRANSPARENT = 0x00000020;
	public const int WS_EX_TOOLWINDOW = 0x00000080;
	public const int WS_EX_LAYERED = 0x00080000;
	public const int WS_EX_NOACTIVATE = 0x08000000;
	public const int GWL_EXSTYLE = -20;

	// ShowWindow
	public const int SW_HIDE = 0;
	public const int SW_SHOWMINNOACTIVE = 7;
	public const int SW_RESTORE = 9;

	// WinEvents
	public const uint EVENT_SYSTEM_MINIMIZEEND = 0x0017;
	public const uint EVENT_OBJECT_SHOW = 0x8002;
	public const uint WINEVENT_OUTOFCONTEXT = 0x0000;
	public const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
	public const int OBJID_WINDOW = 0;
	public const int CHILDID_SELF = 0;

	// Input
	public const uint INPUT_KEYBOARD = 1;
	public const uint KEYEVENTF_KEYUP = 0x0002;
	public const ushort VK_VOLUME_MUTE = 0xAD;

	// Misc
	public const uint MSGFLT_ALLOW = 1;
	public const uint MB_OK = 0x0;
	public const uint MB_ICONINFORMATION = 0x40;
	public const uint MB_ICONERROR = 0x10;

	// SHQueryUserNotificationState results
	public const int QUNS_BUSY = 2;                   // a fullscreen app is running
	public const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
	public const int QUNS_PRESENTATION_MODE = 4;

	[StructLayout(LayoutKind.Sequential)]
	public struct WNDCLASSEXW
	{
		public uint cbSize;
		public uint style;
		public delegate* unmanaged<nint, uint, nint, nint, nint> lpfnWndProc;
		public int cbClsExtra;
		public int cbWndExtra;
		public nint hInstance;
		public nint hIcon;
		public nint hCursor;
		public nint hbrBackground;
		public char* lpszMenuName;
		public char* lpszClassName;
		public nint hIconSm;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct MSG
	{
		public nint hwnd;
		public uint message;
		public nint wParam;
		public nint lParam;
		public uint time;
		public int ptX;
		public int ptY;
		public uint lPrivate;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct MOUSEINPUT
	{
		public int dx;
		public int dy;
		public uint mouseData;
		public uint dwFlags;
		public uint time;
		public nint dwExtraInfo;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct KEYBDINPUT
	{
		public ushort wVk;
		public ushort wScan;
		public uint dwFlags;
		public uint time;
		public nint dwExtraInfo;
	}

	/// <summary>MOUSEINPUT is the largest union member; it sets sizeof(INPUT) to what SendInput expects.</summary>
	[StructLayout(LayoutKind.Explicit)]
	public struct INPUTUNION
	{
		[FieldOffset(0)] public MOUSEINPUT mi;
		[FieldOffset(0)] public KEYBDINPUT ki;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct INPUT
	{
		public uint type;
		public INPUTUNION u;
	}

	// ---- window class / message loop ----

	[LibraryImport("user32.dll", SetLastError = true)]
	public static partial ushort RegisterClassExW(WNDCLASSEXW* lpwcx);

	[LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
	public static partial nint CreateWindowExW(int dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
		int x, int y, int nWidth, int nHeight, nint hWndParent, nint hMenu, nint hInstance, nint lpParam);

	[LibraryImport("user32.dll")]
	public static partial nint DefWindowProcW(nint hWnd, uint msg, nint wParam, nint lParam);

	[LibraryImport("user32.dll")]
	public static partial int GetMessageW(MSG* lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

	[LibraryImport("user32.dll")]
	public static partial nint DispatchMessageW(MSG* lpMsg);

	[LibraryImport("user32.dll")]
	public static partial int PostMessageW(nint hWnd, uint msg, nint wParam, nint lParam);

	[LibraryImport("user32.dll")]
	public static partial void PostQuitMessage(int nExitCode);

	[LibraryImport("user32.dll")]
	public static partial int DestroyWindow(nint hWnd);

	[LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
	public static partial uint RegisterWindowMessageW(string lpString);

	[LibraryImport("user32.dll")]
	public static partial int ChangeWindowMessageFilterEx(nint hwnd, uint message, uint action, nint pChangeFilterStruct);

	[LibraryImport("user32.dll")]
	public static partial nuint SetTimer(nint hWnd, nuint nIDEvent, uint uElapse, nint lpTimerFunc);

	[LibraryImport("user32.dll")]
	public static partial int KillTimer(nint hWnd, nuint uIDEvent);

	[LibraryImport("kernel32.dll")]
	public static partial nint GetModuleHandleW(char* lpModuleName);

	// ---- window queries / manipulation ----

	[LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
	public static partial nint FindWindowW(string? lpClassName, string? lpWindowName);

	[LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
	public static partial nint FindWindowExW(nint hWndParent, nint hWndChildAfter, string? lpszClass, string? lpszWindow);

	[LibraryImport("user32.dll")]
	public static partial int GetClassNameW(nint hWnd, char* lpClassName, int nMaxCount);

	[LibraryImport("user32.dll")]
	public static partial int GetWindowTextLengthW(nint hWnd);

	[LibraryImport("user32.dll")]
	public static partial nint GetWindowLongPtrW(nint hWnd, int nIndex);

	[LibraryImport("user32.dll")]
	public static partial int IsIconic(nint hWnd);

	[LibraryImport("user32.dll")]
	public static partial int ShowWindow(nint hWnd, int nCmdShow);

	[LibraryImport("user32.dll")]
	public static partial nint GetShellWindow();

	/// <summary>The system owns hRgn after a successful call; don't delete it. hRgn = 0 removes the region.</summary>
	[LibraryImport("user32.dll")]
	public static partial int SetWindowRgn(nint hWnd, nint hRgn, int bRedraw);

	[LibraryImport("gdi32.dll")]
	public static partial nint CreateRectRgn(int left, int top, int right, int bottom);

	[LibraryImport("gdi32.dll")]
	public static partial int DeleteObject(nint ho);

	[LibraryImport("user32.dll")]
	public static partial uint GetWindowThreadProcessId(nint hWnd, uint* lpdwProcessId);

	// ---- WinEvents ----

	[LibraryImport("user32.dll")]
	public static partial nint SetWinEventHook(uint eventMin, uint eventMax, nint hmodWinEventProc,
		delegate* unmanaged<nint, uint, nint, int, int, uint, uint, void> pfnWinEventProc,
		uint idProcess, uint idThread, uint dwFlags);

	[LibraryImport("user32.dll")]
	public static partial int UnhookWinEvent(nint hWinEventHook);

	// ---- input / shell / UI ----

	[LibraryImport("user32.dll")]
	public static partial uint SendInput(uint cInputs, INPUT* pInputs, int cbSize);

	[LibraryImport("shell32.dll")]
	public static partial int SHQueryUserNotificationState(int* pquns);

	[LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
	public static partial int MessageBoxW(nint hWnd, string lpText, string lpCaption, uint uType);

	// PlaySound
	public const uint SND_SYNC = 0x0000;
	public const uint SND_NODEFAULT = 0x0002;
	public const uint SND_ALIAS = 0x00010000;

	[LibraryImport("winmm.dll", StringMarshalling = StringMarshalling.Utf16)]
	public static partial int PlaySoundW(string pszSound, nint hmod, uint fdwSound);
}
