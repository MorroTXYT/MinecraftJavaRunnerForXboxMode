using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
class Program
{
    static void Main(string[] args)
    {
        string minecraft = AppContext.BaseDirectory;
        string java = null;

        List<string> minecraftArgs = new List<string>();

        for (int i=0; i < args.Length; i++)
        {
            if (args[i].Equals(
                "-JavaExec",
                StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                    return;

                java = args[++i];
            }
            else
            {
                minecraftArgs.Add(args[i]);
            }
        }

        if (string.IsNullOrWhiteSpace(java) ||
            !File.Exists(java))
            return;

        ProcessStartInfo start = new ProcessStartInfo
        {
            FileName = java,
            WorkingDirectory = minecraft,
            UseShellExecute = false
        };

        foreach (string arg in minecraftArgs)
        {
            start.ArgumentList.Add(arg);
        }

        Process.Start(start);
    }
}
