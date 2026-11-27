using System;
using Microsoft.Win32;

namespace HideVolumeOverlay;

/// <summary>The app's only persistent state is its startup entry in HKCU. No config files, no settings.</summary>
internal static class Config
{
	const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
	const string RunValue = "HideVolumeOverlay";

	/// <summary>
	/// Start with Windows via the per-user Run key, the documented mechanism. It shows up in
	/// Task Manager > Startup apps (where it can be disabled) and needs no admin rights.
	/// </summary>
	public static void SetAutostart(bool on)
	{
		using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);

		if (on)
			key.SetValue(RunValue, $"\"{Environment.ProcessPath}\" -startup", RegistryValueKind.String);
		else
			key.DeleteValue(RunValue, throwOnMissingValue: false);
	}
}
