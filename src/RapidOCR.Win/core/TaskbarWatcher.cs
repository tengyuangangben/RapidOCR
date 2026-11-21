// 文件名: TaskbarWatcher.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 监听 explorer 重建任务栏的 TaskbarCreated 消息，用于恢复托盘图标
// 作用域: RapidOCR.Win 模块内部
// 依赖关系: user32.dll（RegisterWindowMessage）

using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RapidOCR.Win.Core
{
    internal sealed class TaskbarWatcher : NativeWindow, IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string message);

        private readonly uint _message;
        private readonly Action _onTaskbarCreated;

        public TaskbarWatcher(Action onTaskbarCreated)
        {
            _onTaskbarCreated = onTaskbarCreated;
            _message = RegisterWindowMessage("TaskbarCreated");
            CreateHandle(new CreateParams());
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == _message) _onTaskbarCreated?.Invoke();
            base.WndProc(ref message);
        }

        public void Dispose()
        {
            try { DestroyHandle(); } catch { }
        }
    }
}
