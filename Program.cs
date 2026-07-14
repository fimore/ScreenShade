using System.Threading;

namespace ScreenShade;

internal static class Program
{
    private const string SingleInstanceMutexName = @"Local\ScreenShade-8E145A76-C95C-4D6D-9D8A-C5D352E54D75";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show(
                "屏幕遮罩已经在运行。\n\n请点击系统托盘中的图标进行调整。",
                "屏幕遮罩",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();

        try
        {
            Application.Run(new ShadeApplicationContext());
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"屏幕遮罩遇到意外错误：\n\n{exception.Message}",
                "屏幕遮罩",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
