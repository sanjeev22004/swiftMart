using System;
using System.IO;

namespace SwiftMart.Services.OrderAPI.Utility
{
    public static class EnvLoader
    {
        public static void Load()
        {
            var currentDir = new DirectoryInfo(AppContext.BaseDirectory);
            string? envPath = null;

            while (currentDir != null)
            {
                var potentialPath = Path.Combine(currentDir.FullName, ".env");
                if (File.Exists(potentialPath))
                {
                    envPath = potentialPath;
                    break;
                }
                currentDir = currentDir.Parent;
            }

            if (envPath == null)
            {
                // Fallback to checking the current working directory
                var pwdEnv = Path.Combine(Directory.GetCurrentDirectory(), ".env");
                if (File.Exists(pwdEnv))
                {
                    envPath = pwdEnv;
                }
            }

            if (envPath == null)
            {
                return;
            }

            foreach (var line in File.ReadAllLines(envPath))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                {
                    continue;
                }

                var parts = line.Split('=', 2);
                if (parts.Length != 2)
                {
                    continue;
                }

                var key = parts[0].Trim();
                var value = parts[1].Trim();

                if (value.StartsWith("\"") && value.EndsWith("\"") && value.Length >= 2)
                {
                    value = value.Substring(1, value.Length - 2);
                }
                else if (value.StartsWith("'") && value.EndsWith("'") && value.Length >= 2)
                {
                    value = value.Substring(1, value.Length - 2);
                }

                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }
}
