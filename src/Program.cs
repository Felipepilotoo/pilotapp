using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace PilotApp
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            bool created;
            using (var mutex = new Mutex(true, "PilotApp_LMU_Telemetry_SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("O PilotApp já está aberto.", "PilotApp");
                    return;
                }
                try { SetProcessDPIAware(); } catch (Exception) { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => LogError(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => LogError(e.ExceptionObject as Exception);
                bool demo = Array.Exists(args, a => a.Equals("--demo", StringComparison.OrdinalIgnoreCase));
                Application.Run(new MainForm(demo));
            }
        }

        static void LogError(Exception ex)
        {
            try { File.AppendAllText(Path.Combine(Settings.DataDir, "erros.log"), DateTime.Now + "  " + ex + Environment.NewLine); }
            catch (Exception) { }
        }
    }
}
