using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

// Stands in for the game in the end-to-end tests: a window that writes every key it receives
// to a log, one line per event: "<milliseconds>\t<down|up|char>\t<key code or character>".
//
//   Target.exe <window title> <log file> <left> <top>
internal sealed class Target : Form
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly StreamWriter _log;

    private Target(string title, string logPath, int left, int top)
    {
        Text = title;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(left, top);
        ClientSize = new Size(420, 150);
        KeyPreview = true;   // keys sent to the text box and keys posted to the window both land here

        var box = new TextBox { Multiline = true, Dock = DockStyle.Fill, Font = new Font("Consolas", 11f) };
        Controls.Add(box);

        var stream = new FileStream(logPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        _log = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

        KeyDown += (sender, e) => Write("down", ((int)e.KeyCode).ToString(CultureInfo.InvariantCulture));
        KeyUp += (sender, e) => Write("up", ((int)e.KeyCode).ToString(CultureInfo.InvariantCulture));
        KeyPress += (sender, e) => Write("char", e.KeyChar.ToString());
        FormClosed += (sender, e) => _log.Dispose();
    }

    private void Write(string kind, string value)
    {
        _log.WriteLine(_clock.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + "\t" + kind + "\t" + value);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length < 4)
        {
            MessageBox.Show("Target.exe <window title> <log file> <left> <top>");
            return 2;
        }
        Application.EnableVisualStyles();
        Application.Run(new Target(args[0], args[1], int.Parse(args[2], CultureInfo.InvariantCulture), int.Parse(args[3], CultureInfo.InvariantCulture)));
        return 0;
    }
}
