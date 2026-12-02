using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PilotApp
{
    /// <summary>Localiza a instalação do LMU (Steam) e verifica o plugin de memória compartilhada.</summary>
    public static class LmuInstall
    {
        public const string PluginDll = "rFactor2SharedMemoryMapPlugin64.dll";

        public static string FindGameDir()
        {
            var libs = new List<string>();
            try
            {
                string steam = null;
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                    if (k != null) steam = k.GetValue("SteamPath") as string;
                if (string.IsNullOrEmpty(steam))
                    using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                        if (k != null) steam = k.GetValue("InstallPath") as string;
                if (!string.IsNullOrEmpty(steam))
                {
                    steam = steam.Replace('/', '\\');
                    libs.Add(steam);
                    string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                    if (File.Exists(vdf))
                        foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                            libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
                }
            }
            catch (Exception) { }
            libs.Add(@"C:\Program Files (x86)\Steam");
            foreach (var lib in libs)
            {
                string d = Path.Combine(lib, @"steamapps\common\Le Mans Ultimate");
                if (Directory.Exists(d)) return d;
            }
            return null;
        }

        static string ConfigFile(string gameDir) { return Path.Combine(gameDir, @"UserData\player\CustomPluginVariables.json"); }

        /// <summary>Retorna (mensagem, ok, podeAtivar).</summary>
        public static string Check(out bool ok, out bool canEnable)
        {
            ok = false; canEnable = false;
            string dir = FindGameDir();
            if (dir == null) return "Instalação do Le Mans Ultimate não encontrada automaticamente (Steam). Veja o LEIA-ME para ativar o plugin manualmente.";
            string dll = Path.Combine(dir, "Plugins", PluginDll);
            if (!File.Exists(dll))
                return "LMU encontrado em " + dir + ", mas o plugin " + PluginDll + " não está na pasta Plugins. Veja o LEIA-ME.";
            string cfg = ConfigFile(dir);
            if (!File.Exists(cfg)) return "Plugin encontrado. Abra o LMU uma vez para ele criar o arquivo CustomPluginVariables.json.";
            string json = File.ReadAllText(cfg);
            int i = json.IndexOf(PluginDll, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return "Plugin presente, mas ainda não listado no CustomPluginVariables.json. Abra o LMU uma vez e volte aqui.";
            var m = Regex.Match(json.Substring(i), "\"\\s?Enabled\"\\s*:\\s*(\\d)");
            if (m.Success && m.Groups[1].Value == "1") { ok = true; return "Plugin de memória compartilhada ATIVADO em " + dir; }
            canEnable = m.Success;
            return "Plugin encontrado, mas DESATIVADO. Clique em \"Ativar plugin\" (com o LMU fechado) e depois abra o jogo.";
        }

        /// <summary>Ativa somente a chave " Enabled" do plugin (faz backup antes). Não altera mais nada.</summary>
        public static string Enable()
        {
            string dir = FindGameDir();
            if (dir == null) return "LMU não encontrado.";
            string cfg = ConfigFile(dir);
            string json = File.ReadAllText(cfg);
            int i = json.IndexOf(PluginDll, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return "Plugin não listado no arquivo de configuração.";
            var re = new Regex("(\"\\s?Enabled\"\\s*:\\s*)0");
            var m = re.Match(json, i);
            int blockEnd = json.IndexOf('}', i);
            if (!m.Success || (blockEnd > 0 && m.Index > blockEnd)) return "Não foi possível localizar a opção Enabled do plugin.";
            File.Copy(cfg, cfg + ".pilotapp.bak", true);
            json = json.Substring(0, m.Index) + m.Groups[1].Value + "1" + json.Substring(m.Index + m.Length);
            File.WriteAllText(cfg, json, new UTF8Encoding(false));
            return "Plugin ativado (backup salvo como CustomPluginVariables.json.pilotapp.bak). Abra o LMU.";
        }
    }
}
