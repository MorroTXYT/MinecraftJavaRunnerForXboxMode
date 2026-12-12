using System;
using System.Diagnostics;
using System.IO;
class Program
{
    static void Main(string[] args)
    {
        string minecraft = AppContext.BaseDirectory;
        string java = @"C:\Program Files\Java\jdk-25.0.5.0.3\bin\javaw.exe";

        ProcessStartInfo start = new ProcessStartInfo
        {
            FileName = java,
            WorkingDirectory = minecraft,
            UseShellExecute = false
        };

        foreach (string arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        Process.Start(start);
    }
}