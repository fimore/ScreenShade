using System.Runtime.InteropServices;

namespace ScreenShade;

internal static class NativeMethods
{
    internal const int WsExTransparent = 0x00000020;
    internal const int WsExToolWindow = 0x00000080;
    internal const int WsExNoActivate = 0x08000000;
    internal const int WmNcHitTest = 0x0084;
    internal const int HtTransparent = -1;

    private static readonly IntPtr HwndTopmost = new(-1);

    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint ZOrderOnlyFlags = SwpNoMove | SwpNoSize | SwpNoActivate;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint flags);

    internal static void MakeTopmostWithoutActivation(IntPtr handle)
    {
        // 对已经置顶的窗口再设一次 HWND_TOPMOST，同样会把它提到所有置顶窗口
        // （包括其它进程的置顶窗口）的最上面，不需要先降为非置顶。
        SetWindowPos(handle, HwndTopmost, 0, 0, 0, 0, ZOrderOnlyFlags);
    }

    /// <summary>
    /// 按从上到下的顺序，把这些窗口依次叠放到置顶层的最顶端，不激活任何窗口。
    /// </summary>
    internal static void StackTopmostWithoutActivation(IReadOnlyList<IntPtr> handlesTopToBottom)
    {
        // 第一个窗口提到最顶端，其余依次放到前一个的正下方；放在置顶窗口下方的
        // 窗口仍保持置顶。排在前面的窗口只会被往上提，后面的窗口只会落在前面
        // 窗口的下方、其它窗口的上方，所以不会出现“先降后升”那样的中间状态。
        // 层级已经正确时，系统不做任何改变，也不会引起重绘。
        var windowAbove = HwndTopmost;
        foreach (var handle in handlesTopToBottom)
        {
            SetWindowPos(handle, windowAbove, 0, 0, 0, 0, ZOrderOnlyFlags);
            windowAbove = handle;
        }
    }
}
