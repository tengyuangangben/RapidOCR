// 文件名: TranslationPopupForm.Resize.cs
// 作 者: AI自动生成
// 创建时间: 2026-11-21
// 功能描述: 翻译浮窗的无边框拖拽缩放。鼠标靠近窗口四边或四角时显示对应光标，
//           按住左键拖动即可调整窗口大小，并在缩放结束后重排原文对照表格
// 作用域: RapidOCR.Win 界面层（翻译浮窗专用）
// 依赖关系: System.Windows.Forms、System.Drawing

using System;
using System.Drawing;
using System.Windows.Forms;

namespace RapidOCR.Win.UI
{
    internal sealed partial class TranslationPopupForm
    {
        [Flags]
        private enum ResizeEdges
        {
            None = 0,
            Left = 1,
            Right = 2,
            Top = 4,
            Bottom = 8
        }

        private const int ResizeGripLogical = 6;
        private bool _resizing;
        private ResizeEdges _activeEdges;
        private Point _resizeStartCursor;
        private Rectangle _resizeStartBounds;

        private int ResizeGrip => Math.Max(4, (int)Math.Round(ResizeGripLogical * UiScale));

        /// <summary>为窗口边缘区域挂上缩放事件；按钮不参与，避免影响点击。</summary>
        private void EnableResizeSupport()
        {
            HookResize(_headerPanel);
            HookResizeChildren(_headerPanel);
            HookResize(_contentPanel);
            HookResize(_footerPanel);
            HookResizeChildren(_footerPanel);
        }

        private void HookResizeChildren(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is Button) continue;
                HookResize(child);
                if (child.HasChildren) HookResizeChildren(child);
            }
        }

        /// <summary>挂载缩放事件，并记录鼠标移出时恢复的默认光标。</summary>
        private void HookResize(Control control)
        {
            control.MouseMove += OnResizeMouseMove;
            control.MouseDown += OnResizeMouseDown;
            control.MouseUp += OnResizeMouseUp;
            control.MouseLeave += OnResizeMouseLeave;
        }

        private Cursor DefaultCursorFor(Control control)
        {
            return control.Parent == _headerPanel || control == _headerPanel
                ? Cursors.SizeAll
                : Cursors.Default;
        }

        /// <summary>判断鼠标当前是否位于窗口四边/四角的可缩放区域。</summary>
        private ResizeEdges HitTestEdges()
        {
            if (!Visible) return ResizeEdges.None;

            var client = PointToClient(Cursor.Position);
            var grip = ResizeGrip;
            var edges = ResizeEdges.None;

            if (client.X <= grip) edges |= ResizeEdges.Left;
            else if (client.X >= ClientSize.Width - grip - 1) edges |= ResizeEdges.Right;

            if (client.Y <= grip) edges |= ResizeEdges.Top;
            else if (client.Y >= ClientSize.Height - grip - 1) edges |= ResizeEdges.Bottom;

            return edges;
        }

        private static Cursor CursorForEdges(ResizeEdges edges)
        {
            var left = edges.HasFlag(ResizeEdges.Left);
            var right = edges.HasFlag(ResizeEdges.Right);
            var top = edges.HasFlag(ResizeEdges.Top);
            var bottom = edges.HasFlag(ResizeEdges.Bottom);

            if ((left && top) || (right && bottom)) return Cursors.SizeNWSE;
            if ((right && top) || (left && bottom)) return Cursors.SizeNESW;
            if (left || right) return Cursors.SizeWE;
            if (top || bottom) return Cursors.SizeNS;
            return Cursors.Default;
        }

        private void OnResizeMouseMove(object? sender, MouseEventArgs e)
        {
            if (_resizing)
            {
                PerformResize();
                return;
            }

            var control = sender as Control;
            if (control == null) return;

            var edges = HitTestEdges();
            control.Cursor = edges == ResizeEdges.None
                ? DefaultCursorFor(control)
                : CursorForEdges(edges);
        }

        private void OnResizeMouseLeave(object? sender, EventArgs e)
        {
            if (_resizing) return;
            if (sender is Control control)
            {
                control.Cursor = DefaultCursorFor(control);
            }
        }

        private void OnResizeMouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            var edges = HitTestEdges();
            if (edges == ResizeEdges.None) return;

            _resizing = true;
            _activeEdges = edges;
            _resizeStartCursor = Cursor.Position;
            _resizeStartBounds = Bounds;
            if (sender is Control control)
            {
                control.Capture = true;
                control.Cursor = CursorForEdges(edges);
            }
        }

        private void OnResizeMouseUp(object? sender, MouseEventArgs e)
        {
            if (!_resizing) return;

            _resizing = false;
            _activeEdges = ResizeEdges.None;
            if (sender is Control control)
            {
                control.Capture = false;
                control.Cursor = DefaultCursorFor(control);
            }
            ReflowBilingualAfterResize();
        }

        /// <summary>按鼠标位移计算新窗口边界，并限制最小尺寸与屏幕工作区。</summary>
        private void PerformResize()
        {
            var delta = new Size(
                Cursor.Position.X - _resizeStartCursor.X,
                Cursor.Position.Y - _resizeStartCursor.Y);
            var start = _resizeStartBounds;
            var work = Screen.FromRectangle(start).WorkingArea;
            var minWidth = Math.Max(MinimumSize.Width, (int)Math.Round(320 * UiScale));
            var minHeight = Math.Max(MinimumSize.Height, (int)Math.Round(150 * UiScale));

            var left = start.Left;
            var top = start.Top;
            var width = start.Width;
            var height = start.Height;

            if (_activeEdges.HasFlag(ResizeEdges.Left))
            {
                left = Math.Max(Math.Min(start.Left + delta.Width, start.Right - minWidth), work.Left);
                width = start.Right - left;
            }
            else if (_activeEdges.HasFlag(ResizeEdges.Right))
            {
                width = Math.Min(Math.Max(start.Width + delta.Width, minWidth), work.Right - start.Left);
            }

            if (_activeEdges.HasFlag(ResizeEdges.Top))
            {
                top = Math.Max(Math.Min(start.Top + delta.Height, start.Bottom - minHeight), work.Top);
                height = start.Bottom - top;
            }
            else if (_activeEdges.HasFlag(ResizeEdges.Bottom))
            {
                height = Math.Min(Math.Max(start.Height + delta.Height, minHeight), work.Bottom - start.Top);
            }

            var bounds = new Rectangle(left, top, Math.Max(minWidth, width), Math.Max(minHeight, height));
            if (Bounds != bounds) Bounds = bounds;
        }

        /// <summary>手动缩放结束后按新宽度重建原文/译文两列表格，避免列宽停留在旧尺寸。</summary>
        private void ReflowBilingualAfterResize()
        {
            if (!_bilingual || _bilingualTable == null || _translatedLines.Count == 0) return;

            _contentPanel.PerformLayout();
            BuildBilingualLayout();
        }
    }
}
