namespace ClipCycle;

internal static class Program
{
    private const string MutexName = "Local\\ClipCycle.SingleInstance";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, name: MutexName, createdNew: out bool isFirstInstance);

        if (!isFirstInstance)
        {
            // A second launch asks the already-running background instance to show its window.
            IntPtr existingWindow = NativeMethods.FindWindow(null, MainForm.WindowTitle);
            if (existingWindow != IntPtr.Zero)
                NativeMethods.PostMessage(existingWindow, NativeMethods.WmShowApp, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }
}
