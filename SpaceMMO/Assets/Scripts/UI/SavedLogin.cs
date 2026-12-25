using System;
using System.Runtime.InteropServices;

namespace SpaceMMO
{
    internal static class SavedLogin
    {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Credential
        {
            public uint flags, type;
            public string target, comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME modified;
            public uint size;
            public IntPtr blob;
            public uint persist, count;
            public IntPtr attributes, alias;
            public string user;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool CredReadW(string target, uint type, uint flags, out IntPtr data);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool CredWriteW(ref Credential data, uint flags);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredDeleteW(string target, uint type, uint flags);
        [DllImport("advapi32.dll")]
        private static extern void CredFree(IntPtr data);

        public static bool Read(string key, out string login, out string password)
        {
            login = password = "";
            if (!CredReadW(key, 1, 0, out var data)) return false;
            try
            {
                var value = Marshal.PtrToStructure<Credential>(data);
                login = value.user;
                password = Marshal.PtrToStringUni(value.blob, (int)value.size / 2);
                return true;
            }
            finally { CredFree(data); }
        }

        public static bool Save(string key, string login, string password)
        {
            var value = new Credential
            {
                type = 1, persist = 2, target = key, user = login,
                size = (uint)password.Length * 2, blob = Marshal.StringToCoTaskMemUni(password)
            };
            try { return CredWriteW(ref value, 0); }
            finally { Marshal.ZeroFreeCoTaskMemUnicode(value.blob); }
        }

        public static bool Forget(string key) =>
            CredDeleteW(key, 1, 0) || Marshal.GetLastWin32Error() == 1168;
#else
        public static bool Read(string key, out string login, out string password)
        {
            login = password = "";
            return false;
        }
        public static bool Save(string key, string login, string password) => false;
        public static bool Forget(string key) => true;
#endif
    }
}
