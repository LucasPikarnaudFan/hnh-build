// Programme d'essai : provoque chez lui une vraie faute d'accès mémoire (lecture à l'adresse 8,
// dans ntdll.dll), l'attrape, et écrit un vrai fichier de vidage (minidump) avec
// MiniDumpWriteDump, exception comprise. Aucune fenêtre, aucune boîte d'erreur, et le
// programme ne plante jamais pour de bon : la faute est toujours attrapée (code de sortie 0).
//   essai-vidage.exe <fichier.dmp>
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;

static class EssaiVidage
{
    // MINIDUMP_EXCEPTION_INFORMATION (alignée sur 4 octets : 16 octets en tout).
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct InfoException
    {
        public uint Fil;
        public IntPtr Pointeurs;
        public int PointeursClient;
    }

    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] static extern uint SetErrorMode(uint mode);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr processus, uint code);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void Copier(byte[] vers, IntPtr de, UIntPtr combien);
    [DllImport("dbghelp.dll", SetLastError = true)]
    static extern bool MiniDumpWriteDump(IntPtr processus, uint pid, SafeHandle fichier, uint genre, ref InfoException exception, IntPtr flux, IntPtr rappel);

    static string fichier, attrape = "", moment = "", message = "";
    static bool ecrit;
    static uint code;

    // Écrit le vidage avec l'exception en cours. Ne lève jamais d'exception ; rend toujours vrai.
    [HandleProcessCorruptedStateExceptions, SecurityCritical]
    static bool Ecrire(string quand)
    {
        if (ecrit) return true;
        try
        {
            IntPtr p = Marshal.GetExceptionPointers();
            if (p == IntPtr.Zero) { message = "pas de description de l'exception (" + quand + ")"; return true; }
            code = (uint)Marshal.ReadInt32(Marshal.ReadIntPtr(p));
            using (var f = new FileStream(fichier, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                var info = new InfoException { Fil = GetCurrentThreadId(), Pointeurs = p, PointeursClient = 0 };
                using (Process moi = Process.GetCurrentProcess())
                    ecrit = MiniDumpWriteDump(moi.Handle, (uint)moi.Id, f.SafeFileHandle, 0 /* MiniDumpNormal */, ref info, IntPtr.Zero, IntPtr.Zero);
                if (ecrit) moment = quand; else message = "MiniDumpWriteDump a échoué (erreur 0x" + Marshal.GetLastWin32Error().ToString("X8") + ")";
            }
        }
        catch (Exception x) { message = x.Message; }
        return true;
    }

    [HandleProcessCorruptedStateExceptions, SecurityCritical]
    static void FauterDedans()
    {
        try
        {
            Copier(new byte[4], new IntPtr(8), new UIntPtr(4));     // lecture interdite : faute d'accès mémoire dans ntdll.dll
        }
        catch (Exception x) when (Ecrire("pendant la recherche de qui attrape la faute"))
        {
            attrape = x.GetType().Name;
        }
    }

    [HandleProcessCorruptedStateExceptions, SecurityCritical]
    static void Fauter()
    {
        try { FauterDedans(); }
        catch (Exception x)
        {
            // Filet : si le filtre ci-dessus n'a pas été appelé, la faute arrive ici.
            attrape = x.GetType().Name;
            Ecrire("une fois la faute attrapée");
        }
    }

    // Dernier filet : rien ne doit arriver jusqu'au rapport d'erreurs de Windows.
    [HandleProcessCorruptedStateExceptions, SecurityCritical]
    static void NonTraitee(object s, UnhandledExceptionEventArgs e)
    {
        TerminateProcess(GetCurrentProcess(), 3);
    }

    [HandleProcessCorruptedStateExceptions, SecurityCritical]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length < 1) { Console.Error.WriteLine("usage : essai-vidage.exe <fichier.dmp>"); return 2; }
            try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); } catch { }
            SetErrorMode(0x0001 | 0x0002 | 0x8000);
            AppDomain.CurrentDomain.UnhandledException += NonTraitee;
            fichier = Path.GetFullPath(args[0]);
            Fauter();
            if (!ecrit) { Console.Error.WriteLine("vidage non écrit : " + message + " (attrapé : " + attrape + ")"); return 1; }
            Console.WriteLine("faute attrapée : " + attrape + ", code 0x" + code.ToString("X8") + " ; vidage écrit " + moment + " : " + new FileInfo(fichier).Length + " octets");
            return 0;
        }
        catch (Exception x)
        {
            try { Console.Error.WriteLine("erreur : " + x.Message); } catch { }
            return 4;
        }
    }
}
