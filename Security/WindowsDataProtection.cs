using System.Runtime.InteropServices;
using System.Text;

namespace Browser.Security;

internal static class WindowsDataProtection
{
    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob { public int Length; public IntPtr Data; }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref DataBlob input, string? description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, uint flags, out DataBlob output);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(ref DataBlob input, IntPtr description,
        IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out DataBlob output);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    public static byte[] Protect(byte[] plain) => Transform(plain, true);
    public static byte[] Unprotect(byte[] cipher) => Transform(cipher, false);

    private static byte[] Transform(byte[] source, bool protect)
    {
        if (source.Length == 0) return Array.Empty<byte>();
        var inputPtr = Marshal.AllocHGlobal(source.Length);
        try
        {
            Marshal.Copy(source, 0, inputPtr, source.Length);
            var input = new DataBlob { Length = source.Length, Data = inputPtr };
            DataBlob output;
            var ok = protect
                ? CryptProtectData(ref input, "PacketStauzer secure data", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output)
                : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output);
            if (!ok) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                var result = new byte[output.Length];
                Marshal.Copy(output.Data, result, 0, output.Length);
                return result;
            }
            finally { if (output.Data != IntPtr.Zero) LocalFree(output.Data); }
        }
        finally { Marshal.FreeHGlobal(inputPtr); }
    }

    public static string ProtectText(string value) =>
        Convert.ToBase64String(Protect(Encoding.UTF8.GetBytes(value)));

    public static string UnprotectText(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return Encoding.UTF8.GetString(Unprotect(Convert.FromBase64String(value)));
    }
}