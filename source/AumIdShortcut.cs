using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

internal static class AumIdShortcut
{
	[ComImport]
	[Guid("00021401-0000-0000-C000-000000000046")]
	private class ShellLinkCOM
	{
	}

	[ComImport]
	[ComVisible(true)]
	[Guid("000214F9-0000-0000-C000-000000000046")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IShellLinkW
	{
		void GetPath([Out] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);

		void GetIDList(out IntPtr ppidl);

		void SetIDList(IntPtr pidl);

		void GetDescription([Out] StringBuilder pszName, int cch);

		void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);

		void GetWorkingDirectory([Out] StringBuilder pszDir, int cch);

		void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);

		void GetArguments([Out] StringBuilder pszArgs, int cch);

		void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);

		void GetHotkey(out short pwHotkey);

		void SetHotkey(short wHotkey);

		void GetShowCmd(out int piShowCmd);

		void SetShowCmd(int iShowCmd);

		void GetIconLocation([Out] StringBuilder pszIconPath, int cch, out int piIcon);

		void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);

		void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);

		void Resolve(IntPtr hwnd, uint fFlags);

		void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
	}

	[ComImport]
	[ComVisible(true)]
	[Guid("0000010B-0000-0000-C000-000000000046")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IPersistFile
	{
		void GetClassID(out Guid pClassID);

		[PreserveSig]
		int IsDirty();

		void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);

		void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);

		void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);

		void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
	}

	[ComImport]
	[ComVisible(true)]
	[Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IPropertyStore
	{
		void GetCount(out uint cProps);

		void GetAt(uint iProp, out PROPERTYKEY pkey);

		void GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);

		void SetValue(ref PROPERTYKEY key, ref PROPVARIANT pv);

		void Commit();
	}

	private struct PROPERTYKEY
	{
		public Guid fmtid;

		public uint pid;
	}

	[StructLayout(LayoutKind.Explicit)]
	private struct PROPVARIANT
	{
		[FieldOffset(0)]
		public ushort vt;

		[FieldOffset(8)]
		public IntPtr pwszVal;
	}

	public static void Ensure()
	{
		try
		{
			string location = Assembly.GetExecutingAssembly().Location;
			if (!string.IsNullOrEmpty(location))
			{
				string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs");
				string pszFileName = Path.Combine(path, "喜加一助手.lnk");
				IShellLinkW shellLinkW = (IShellLinkW)new ShellLinkCOM();
				shellLinkW.SetPath(location);
				shellLinkW.SetWorkingDirectory(Path.GetDirectoryName(location));
				shellLinkW.SetDescription("喜加一助手 - Steam 限时免费自动领取");
				shellLinkW.SetIconLocation(location, 0);
				IPropertyStore propertyStore = (IPropertyStore)shellLinkW;
				PROPERTYKEY pROPERTYKEY = default(PROPERTYKEY);
				pROPERTYKEY.fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
				pROPERTYKEY.pid = 5u;
				PROPERTYKEY key = pROPERTYKEY;
				PROPVARIANT pv = default(PROPVARIANT);
				pv.vt = 31;
				pv.pwszVal = Marshal.StringToCoTaskMemUni("whits.SteamXiJiaYi");
				propertyStore.SetValue(ref key, ref pv);
				propertyStore.Commit();
				CoTaskMemFree(pv.pwszVal);
				IPersistFile persistFile = (IPersistFile)shellLinkW;
				persistFile.Save(pszFileName, fRemember: true);
			}
		}
		catch (Exception ex)
		{
			Config.LogError("AUMID快捷方式创建失败: " + ex.Message);
		}
	}

	[DllImport("ole32.dll")]
	private static extern void CoTaskMemFree(IntPtr pv);
}
