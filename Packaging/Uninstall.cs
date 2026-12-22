using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

static class Uninstall {
    [STAThread]
    static void Main() {
        const string title = "卸载海斗宝宝助手";
        var current = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        var root = current.Parent;
        var updater = root == null ? null : Path.Combine(root.FullName, "Update.exe");
        if (!current.Name.Equals("current", StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(Path.Combine(current.FullName, "HexBB.exe")) || !File.Exists(updater)) {
            MessageBox.Show("找不到卸载程序。请打开 Windows 设置 → 应用 → 已安装的应用，找到 HexBB 并选择卸载。", title);
            return;
        }
        if (MessageBox.Show("确定要卸载海斗宝宝助手（HexBB）吗？", title,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try {
            Process.Start(new ProcessStartInfo(updater, "--uninstall") {
                WorkingDirectory = root.FullName, UseShellExecute = false
            });
        } catch (Exception error) {
            MessageBox.Show("无法启动卸载程序。" + error.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
