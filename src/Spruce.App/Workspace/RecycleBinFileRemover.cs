using System;
using System.IO;
using System.Runtime.InteropServices;
using Spruce.Core.Storage;

namespace Spruce.App.Workspace;

/// <summary>
/// Sends a capture's files to the Windows Recycle Bin (the owner keeps the collection as an archive; a slip must be
/// recoverable). Uses SHFileOperation with FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI: no dialog,
/// no progress window, no question. Throws <see cref="IOException"/> when the shell reports a failure or an abort.
/// Note: on a drive without a Recycle Bin (network share, some removable drives) Windows deletes permanently.
/// </summary>
public sealed class RecycleBinFileRemover : IFileRemover
{
    private const uint FO_DELETE = 0x0003;
    private const ushort FOF_SILENT = 0x0004;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOERRORUI = 0x0400;

    /// <summary>The flags of every call; kept visible for the unit test.</summary>
    internal const ushort Flags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI;

    public void Remove(string path)
    {
        var op = new SHFILEOPSTRUCT
        {
            hwnd = IntPtr.Zero,
            wFunc = FO_DELETE,
            pFrom = FromList(path),
            fFlags = Flags,
        };
        var result = SHFileOperation(ref op);
        if (result != 0)
            throw new IOException($"\"{path}\" konnte nicht in den Papierkorb verschoben werden (Shell-Fehler 0x{result:X}).");
        if (op.fAnyOperationsAborted)
            throw new IOException($"Verschieben von \"{path}\" in den Papierkorb wurde abgebrochen.");
    }

    /// <summary>
    /// SHFileOperation wants a list of full paths, each ended by a NUL and the list by a second NUL. The marshaller
    /// appends the final NUL; this adds the one after the path. A relative path would be resolved against the shell's
    /// current directory, so it is made absolute first.
    /// </summary>
    internal static string FromList(string path) => Path.GetFullPath(path) + "\0";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);
}
