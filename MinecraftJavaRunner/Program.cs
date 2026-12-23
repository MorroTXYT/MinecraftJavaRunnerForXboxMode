
using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

class Program
{
    // Window navigation constants.
    private const uint GW_OWNER = 4;
    private const uint GW_HWNDPREV = 3;

    // Window display state constant.
    private const int SW_RESTORE = 9;

    // SetWindowPos behavior flags.
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOOWNERZORDER = 0x0200;

    // Keyboard input constants.
    private const uint INPUT_KEYBOARD = 1;
    private const ushort VK_MENU = 0x12;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    // Callback delegate used to enumerate windows.
    private delegate bool EnumWindowsProc(
        IntPtr hWnd, IntPtr lParam);

    // Structure containing a window's screen coordinates.
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    // Structure representing mouse input.
    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    // Structure representing keyboard input.
    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    // Structure representing hardware input.
    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    // Union containing the different input structures.
    [StructLayout(LayoutKind.Explicit)]
    private struct INPUTUNION
    {
        [FieldOffset(0)]
        public MOUSEINPUT mi;

        [FieldOffset(0)]
        public KEYBDINPUT ki;

        [FieldOffset(0)]
        public HARDWAREINPUT hi;
    }

    // General input structure used by SendInput.
    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public INPUTUNION U;
    }

    // Retrieves the handle of the currently active window.
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    // Attempts to bring a window to the foreground.
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(
        IntPtr hWnd);

    // Checks whether a window handle is valid.
    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    // Checks whether a window is currently visible.
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    // Retrieves information about a specified window.
    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(
        IntPtr hWnd, uint uCmd);

    // Retrieves the process ID associated with a window.
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(
        IntPtr hWnd, out uint processId);

    // Enumerates all top-level windows.
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(
        EnumWindowsProc callback, IntPtr lParam);

    // Retrieves the bounding rectangle of a window.
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(
        IntPtr hWnd, out RECT rect);

    // Asynchronously changes a window's display state.
    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(
        IntPtr hWnd, int nCmdShow);

    // Brings a window to the top of the Z-order.
    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(
        IntPtr hWnd);

    // Changes a window's position in the Z-order.
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int X,
        int Y,
        int cx,
        int cy,
        uint uFlags);

    // Sends simulated keyboard or mouse input.
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(
        uint cInputs,
        INPUT[] pInputs,
        int cbSize);

    static async Task Main(string[] args)
    {
        // Use the launcher's directory as Minecraft's working directory.
        string minecraft = AppContext.BaseDirectory;
        string java = null;

        // Store all Minecraft arguments separately.
        List<string> minecraftArgs = new List<string>();

        // Parse the command-line arguments.
        for (int i = 0; i < args.Length; i++)
        {
            // Look for the custom Java executable parameter.
            if (args[i].Equals(
                "-JavaExec",
                StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                    return;

                // Retrieve the Java executable path.
                java = args[++i];
            }
            else
            {
                // Preserve all other Minecraft arguments.
                minecraftArgs.Add(args[i]);
            }
        }

        // Stop if the Java executable path is missing or invalid.
        if (string.IsNullOrWhiteSpace(java) ||
            !File.Exists(java))
            return;

        // Configure the Java process.
        ProcessStartInfo start = new ProcessStartInfo
        {
            FileName = java,
            WorkingDirectory = minecraft,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        // Forward all Minecraft arguments to Java.
        foreach (string arg in minecraftArgs)
        {
            start.ArgumentList.Add(arg);
        }

        // Capture the window that launched this program (Xbox).
        IntPtr xboxWindow = GetForegroundWindow();

        // Start the Minecraft Java process.
        Process? process = Process.Start(start);

        if (process == null)
            return;

        // Keep Minecraft above Xbox and attempt to activate it.
        await KeepMinecraftAboveXbox(
            process, xboxWindow);
    }

    private static IntPtr FindMinecraftWindow(int pid)
    {
        // Store the best matching window handle.
        IntPtr bestWindow = IntPtr.Zero;
        long largestArea = 0;

        // Enumerate all top-level windows.
        EnumWindows((hWnd, lParam) =>
        {
            // Retrieve the process ID associated with this window.
            GetWindowThreadProcessId(
                hWnd, out uint windowPid);

            // Ignore windows belonging to other processes.
            if (windowPid != (uint)pid)
                return true;

            // Ignore invisible windows.
            if (!IsWindowVisible(hWnd))
                return true;

            // Ignore owned windows and secondary dialogs.
            if (GetWindow(hWnd, GW_OWNER) != IntPtr.Zero)
                return true;

            // Retrieve the window dimensions.
            if (GetWindowRect(hWnd, out RECT rect))
            {
                long width =
                    (long)rect.Right - rect.Left;

                long height =
                    (long)rect.Bottom - rect.Top;

                // Calculate the window's total area.
                long area = width * height;

                // Select the largest visible window.
                if (area > largestArea)
                {
                    largestArea = area;
                    bestWindow = hWnd;
                }
            }

            return true;

        }, IntPtr.Zero);

        // Return the selected Minecraft window handle.
        return bestWindow;
    }

    private static bool SendAltKey()
    {
        // Create an ALT key press event.
        INPUT keyDown = new INPUT
        {
            type = INPUT_KEYBOARD
        };

        keyDown.U.ki = new KEYBDINPUT
        {
            wVk = VK_MENU
        };

        // Create an ALT key release event.
        INPUT keyUp = new INPUT
        {
            type = INPUT_KEYBOARD
        };

        keyUp.U.ki = new KEYBDINPUT
        {
            wVk = VK_MENU,
            dwFlags = KEYEVENTF_KEYUP
        };

        // Combine both events into a single input array.
        INPUT[] inputs =
        {
            keyDown,
            keyUp
        };

        // Send the simulated ALT key press and release.
        return SendInput(
            (uint)inputs.Length,
            inputs,
            Marshal.SizeOf<INPUT>()) == inputs.Length;
    }

    private static async Task KeepMinecraftAboveXbox(
        Process process, IntPtr xboxWindow)
    {
        // Stop if the Xbox window handle is invalid.
        if (xboxWindow == IntPtr.Zero)
            return;

        // Track whether the initial restoration was performed.
        bool restored = false;

        // Track whether the ALT key was already simulated.
        bool altSent = false;

        // Track whether Minecraft successfully received focus.
        bool focused = false;

        // Continue monitoring while Minecraft is running.
        while (!process.HasExited)
        {
            // Stop if the original Xbox window no longer exists.
            if (!IsWindow(xboxWindow))
                return;

            // Find Minecraft's main window using its process ID.
            IntPtr minecraftWindow =
                FindMinecraftWindow(process.Id);

            if (minecraftWindow != IntPtr.Zero)
            {
                // Restore Minecraft's window only once.
                if (!restored)
                {
                    ShowWindowAsync(
                        minecraftWindow, SW_RESTORE);

                    restored = true;
                }

                // Keep Minecraft above the Xbox window.
                IntPtr aboveXbox =
                    GetWindow(xboxWindow, GW_HWNDPREV);

                if (aboveXbox != minecraftWindow)
                {
                    SetWindowPos(
                        minecraftWindow,
                        aboveXbox,
                        0, 0, 0, 0,
                        SWP_NOMOVE |
                        SWP_NOSIZE |
                        SWP_NOACTIVATE |
                        SWP_NOOWNERZORDER);
                }

                // Attempt to activate Minecraft if it is not focused.
                if (!focused)
                {
                    // Simulate the ALT key only once.
                    if (!altSent)
                    {
                        SendAltKey();
                        altSent = true;
                    }

                    // Bring Minecraft to the top of the Z-order.
                    BringWindowToTop(minecraftWindow);

                    // Request foreground activation.
                    SetForegroundWindow(minecraftWindow);

                    // Check whether Minecraft actually received focus.
                    focused =
                        GetForegroundWindow() == minecraftWindow;
                }
            }

            // Wait before checking the windows again.
            await Task.Delay(150);
        }
    }
}
