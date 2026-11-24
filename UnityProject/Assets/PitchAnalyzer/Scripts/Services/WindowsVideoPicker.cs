using System;
using System.Runtime.InteropServices;
using System.Text;

namespace PitchAnalyzer.Unity
{
    internal static class WindowsVideoPicker
    {
        public static string Pick(bool save = false)
        {
#if UNITY_EDITOR_WIN
            if (save) return UnityEditor.EditorUtility.SaveFilePanel("랜드마크 JSON 저장", "", "pose-landmarks", "json");
            return UnityEditor.EditorUtility.OpenFilePanel("MP4 영상 선택", "", "mp4");
#elif UNITY_STANDALONE_WIN
            var dialog = new OpenFileName
            {
                Size = Marshal.SizeOf<OpenFileName>(), Owner = GetActiveWindow(),
                Filter = save ? "JSON\0*.json\0\0" : "MP4 video\0*.mp4\0\0", File = new StringBuilder(32768), MaxFile = 32768,
                Title = save ? "랜드마크 JSON 저장" : "MP4 영상 선택", DefaultExtension = save ? "json" : "mp4",
                Flags = 0x00080000 | 0x00000800 | 0x00000008 | (save ? 0x00000002 : 0x00001000)
            };
            if (save ? GetSaveFileNameW(dialog) : GetOpenFileNameW(dialog)) return dialog.File.ToString();
            uint error = CommDlgExtendedError();
            if (error != 0) throw new InvalidOperationException($"Windows 파일 선택 오류 0x{error:X}.");
#endif
            return null;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private sealed class OpenFileName
        {
            public int Size;
            public IntPtr Owner, Instance;
            public string Filter;
            public IntPtr CustomFilter;
            public int MaxCustomFilter, FilterIndex;
            public StringBuilder File;
            public int MaxFile;
            public IntPtr FileTitle;
            public int MaxFileTitle;
            public string InitialDirectory, Title;
            public int Flags;
            public ushort FileOffset, FileExtension;
            public string DefaultExtension;
            public IntPtr CustomData, Hook, TemplateName, Reserved;
            public int Reserved32, ExtendedFlags;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetOpenFileNameW([In, Out] OpenFileName dialog);

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSaveFileNameW([In, Out] OpenFileName dialog);

        [DllImport("comdlg32.dll")]
        private static extern uint CommDlgExtendedError();

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();
#endif
    }
}
