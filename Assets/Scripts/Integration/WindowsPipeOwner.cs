#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal static class WindowsPipeOwner
{
    private const uint TokenQuery = 0x0008;
    private const int TokenUser = 1;
    private const int KernelObject = 6;
    private const uint OwnerSecurityInformation = 1;

    internal static void Verify(SafePipeHandle pipe)
    {
        uint error = GetSecurityInfo(pipe, KernelObject, OwnerSecurityInformation,
            out var owner, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out var descriptor);
        if (error != 0)
            throw new Win32Exception((int)error);

        try
        {
            if (!OpenProcessToken(GetCurrentProcess(), TokenQuery, out var token))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            try
            {
                GetTokenInformation(token, TokenUser, IntPtr.Zero, 0, out int size);
                if (size <= 0)
                    throw new Win32Exception(Marshal.GetLastWin32Error());

                var user = Marshal.AllocHGlobal(size);
                try
                {
                    if (!GetTokenInformation(token, TokenUser, user, size, out _))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                    if (!EqualSid(owner, Marshal.ReadIntPtr(user)))
                        throw new UnauthorizedAccessException("Named pipe Python dimiliki akun Windows lain.");
                }
                finally
                {
                    Marshal.FreeHGlobal(user);
                }
            }
            finally
            {
                CloseHandle(token);
            }
        }
        finally
        {
            LocalFree(descriptor);
        }
    }

    [DllImport("advapi32.dll")]
    private static extern uint GetSecurityInfo(SafePipeHandle handle, int objectType, uint securityInfo,
        out IntPtr owner, IntPtr group, IntPtr dacl, IntPtr sacl, out IntPtr descriptor);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(IntPtr token, int infoClass, IntPtr info,
        int infoSize, out int requiredSize);

    [DllImport("advapi32.dll")]
    private static extern bool EqualSid(IntPtr first, IntPtr second);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr handle);
}
#endif
