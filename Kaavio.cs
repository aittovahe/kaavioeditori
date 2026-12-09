using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace Kaavioeditori
{
    enum Tool { Box, Arrow, Text }

    sealed class DiagramItem
    {
        internal static readonly Color Ink = Color.FromArgb(32, 47, 62);
        internal static readonly Color Accent = Color.FromArgb(32, 94, 135);

        private readonly Tool tool;
        private readonly Rectangle box;
        private readonly Point arrowStart;
        private readonly Point arrowEnd;
        private readonly string label;

        private DiagramItem(Tool tool, Rectangle box, string label, Point arrowStart, Point arrowEnd)
        {
            this.tool = tool;
            this.box = box;
            this.label = label;
            this.arrowStart = arrowStart;
            this.arrowEnd = arrowEnd;
        }

        internal static DiagramItem Box(Point start, Point end)
        {
            return new DiagramItem(Tool.Box, Rectangle.FromLTRB(
                Math.Min(start.X, end.X), Math.Min(start.Y, end.Y),
                Math.Max(start.X, end.X), Math.Max(start.Y, end.Y)), null, Point.Empty, Point.Empty);
        }

        internal static DiagramItem Text(Point location, string label)
        {
            return new DiagramItem(Tool.Text, new Rectangle(location, Size.Empty), label, Point.Empty, Point.Empty);
        }

        internal static DiagramItem Arrow(Point start, Point end)
        {
            return new DiagramItem(Tool.Arrow, Rectangle.Empty, null, start, end);
        }

        internal static float Distance(PointF a, PointF b)
        {
            float dx = b.X - a.X;
            float dy = b.Y - a.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        internal void Draw(Graphics graphics, Font font, bool preview)
        {
            if (tool == Tool.Text)
            {
                using (var brush = new SolidBrush(Ink))
                using (var format = new StringFormat(StringFormat.GenericTypographic))
                    graphics.DrawString(label, font, brush, box.Location, format);
                return;
            }

            using (var pen = new Pen(preview ? Accent : Ink, 2))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                if (tool == Tool.Box)
                {
                    if (preview)
                        pen.DashStyle = DashStyle.Dash;
                    graphics.DrawRectangle(pen, box);
                    return;
                }

                graphics.DrawLine(pen, arrowStart, arrowEnd);
                float distance = Distance(arrowStart, arrowEnd);
                float dx = (arrowEnd.X - arrowStart.X) / distance;
                float dy = (arrowEnd.Y - arrowStart.Y) / distance;
                float length = Math.Min(12, distance);
                float halfWidth = length * 5 / 12;
                var left = new PointF(arrowEnd.X - length * dx - halfWidth * dy,
                    arrowEnd.Y - length * dy + halfWidth * dx);
                var right = new PointF(arrowEnd.X - length * dx + halfWidth * dy,
                    arrowEnd.Y - length * dy - halfWidth * dx);
                using (var brush = new SolidBrush(Ink))
                    graphics.FillPolygon(brush, new PointF[] { arrowEnd, left, right });
            }
        }
    }

    sealed class Diagram
    {
        private sealed class Change
        {
            internal DiagramItem Added;
            internal DiagramItem[] Cleared;
        }

        private readonly List<DiagramItem> items = new List<DiagramItem>();
        private readonly Stack<Change> undo = new Stack<Change>();
        private readonly Stack<Change> redo = new Stack<Change>();

        internal bool CanUndo { get { return undo.Count > 0; } }
        internal bool CanRedo { get { return redo.Count > 0; } }
        internal bool IsEmpty { get { return items.Count == 0; } }

        internal void Add(DiagramItem item)
        {
            items.Add(item);
            undo.Push(new Change { Added = item });
            redo.Clear();
        }

        internal void Clear()
        {
            if (IsEmpty)
                return;
            undo.Push(new Change { Cleared = items.ToArray() });
            items.Clear();
            redo.Clear();
        }

        internal void Undo()
        {
            if (!CanUndo)
                return;
            Change change = undo.Pop();
            if (change.Cleared != null)
                items.AddRange(change.Cleared);
            else
                items.RemoveAt(items.Count - 1);
            redo.Push(change);
        }

        internal void Redo()
        {
            if (!CanRedo)
                return;
            Change change = redo.Pop();
            if (change.Cleared != null)
                items.Clear();
            else
                items.Add(change.Added);
            undo.Push(change);
        }

        internal void Draw(Graphics graphics, Font font)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            foreach (DiagramItem item in items)
                item.Draw(graphics, font, false);
        }

        internal void SavePng(Stream output, Size size, Font font)
        {
            using (var bitmap = new Bitmap(size.Width, size.Height))
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(Color.White);
                    Draw(graphics, font);
                }
                bitmap.Save(output, ImageFormat.Png);
            }
        }
    }

    sealed class DrawingSurface : Control
    {
        internal DrawingSurface()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            TabStop = true;
            AccessibleName = "Piirtoalue";
            SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        }
    }

    sealed class Editor : Form, IMessageFilter
    {
        private static readonly string[] ToolNames = { "Laatikko", "Nuoli", "Teksti" };
        private const int MenuWidth = 152;
        private const int MenuRowHeight = 32;

        private readonly Diagram diagram = new Diagram();
        private readonly DrawingSurface surface = new DrawingSurface();
        private readonly Panel viewport = new Panel();
        private readonly Button undo;
        private readonly Button redo;
        private readonly Label toolLabel = new Label();
        private readonly Font diagramFont = new Font("Segoe UI", 17, GraphicsUnit.Pixel);
        private readonly List<Point> samples = new List<Point>();

        private Tool activeTool;
        private Point dragStart;
        private Point dragEnd;
        private bool dragging;
        private Rectangle toolMenu;
        private int menuSelection;
        private int wheelRemainder;
        private TextBox textEditor;

        internal Editor()
        {
            Text = "Kaavioeditori";
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1080, 700);
            MinimumSize = new Size(590, 380);
            Font = SystemFonts.MessageBoxFont;

            var toolbar = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 50, ColumnCount = 5, RowCount = 1,
                Padding = new Padding(8, 6, 8, 6), BackColor = Color.FromArgb(238, 243, 247)
            };
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            undo = AddButton(toolbar, 0, "Kumoa", delegate { diagram.Undo(); RefreshDiagram(); });
            redo = AddButton(toolbar, 1, "Tee uudelleen", delegate { diagram.Redo(); RefreshDiagram(); });
            AddButton(toolbar, 2, "Uusi", delegate { diagram.Clear(); RefreshDiagram(); });
            AddButton(toolbar, 3, "Tallenna kuva", SaveImage);
            toolLabel.Dock = DockStyle.Fill;
            toolLabel.TextAlign = ContentAlignment.MiddleCenter;
            toolLabel.ForeColor = DiagramItem.Ink;
            toolbar.Controls.Add(toolLabel, 4, 0);

            viewport.Dock = DockStyle.Fill;
            viewport.AutoScroll = true;
            surface.Size = new Size(1, 1);
            viewport.Controls.Add(surface);
            viewport.Resize += delegate { GrowSurface(); };
            viewport.Scroll += delegate { CloseToolMenu(); };
            Controls.Add(viewport);
            Controls.Add(toolbar);
            Layout += delegate { GrowSurface(); };

            surface.Paint += PaintSurface;
            surface.MouseDown += SurfaceMouseDown;
            surface.MouseMove += SurfaceMouseMove;
            surface.MouseUp += SurfaceMouseUp;
            surface.MouseCaptureChanged += delegate
            {
                if (dragging && !surface.Capture)
                    CancelDrag();
            };
            Deactivate += delegate { CloseToolMenu(); CancelDrag(); };
            Application.AddMessageFilter(this);
            SelectTool(Tool.Box);
            RefreshDiagram();
        }

        private Button AddButton(TableLayoutPanel toolbar, int column, string title, Action run)
        {
            var button = new Button { Text = title, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(8, 0, 8, 0) };
            button.Click += delegate { EndText(false); run(); };
            toolbar.Controls.Add(button, column, 0);
            return button;
        }

        private void GrowSurface()
        {
            Size size = new Size(Math.Max(surface.Width, viewport.ClientSize.Width),
                Math.Max(surface.Height, viewport.ClientSize.Height));
            if (size != surface.Size)
                surface.Size = size;
        }

        private void SelectTool(Tool tool)
        {
            activeTool = tool;
            surface.Cursor = tool == Tool.Text ? Cursors.IBeam : Cursors.Cross;
            toolLabel.Text = ToolNames[(int)tool] + "  ·  Vaihda oikealla klikkauksella";
            CloseToolMenu();
        }

        private void RefreshDiagram()
        {
            undo.Enabled = diagram.CanUndo;
            redo.Enabled = diagram.CanRedo;
            surface.Invalidate();
        }

        private void PaintSurface(object sender, PaintEventArgs e)
        {
            diagram.Draw(e.Graphics, diagramFont);
            if (dragging && activeTool == Tool.Box)
                DiagramItem.Box(dragStart, dragEnd).Draw(e.Graphics, diagramFont, true);
            if (dragging && activeTool == Tool.Arrow && samples.Count > 1)
            {
                using (var pen = new Pen(DiagramItem.Accent, 2))
                {
                    pen.LineJoin = LineJoin.Round;
                    e.Graphics.DrawLines(pen, samples.ToArray());
                }
            }
            if (!toolMenu.IsEmpty)
                PaintToolMenu(e.Graphics);
        }

        private void PaintToolMenu(Graphics graphics)
        {
            using (var border = new Pen(Color.FromArgb(157, 176, 191)))
            using (var selection = new SolidBrush(Color.FromArgb(222, 237, 248)))
            {
                graphics.FillRectangle(Brushes.White, toolMenu);
                for (int i = 0; i < ToolNames.Length; i++)
                {
                    var row = new Rectangle(toolMenu.X + 1, toolMenu.Y + i * MenuRowHeight,
                        toolMenu.Width - 2, MenuRowHeight);
                    if (i == menuSelection)
                        graphics.FillRectangle(selection, row);
                    row.X += 12;
                    row.Width -= 12;
                    TextRenderer.DrawText(graphics, ToolNames[i], Font, row, DiagramItem.Ink,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                graphics.DrawRectangle(border, toolMenu.X, toolMenu.Y, toolMenu.Width - 1, toolMenu.Height - 1);
            }
        }

        private void OpenToolMenu(Point location)
        {
            const int height = MenuRowHeight * 3;
            Point firstVisible = surface.PointToClient(viewport.PointToScreen(Point.Empty));
            int right = firstVisible.X + viewport.ClientSize.Width;
            int bottom = firstVisible.Y + viewport.ClientSize.Height;
            int x = Math.Max(firstVisible.X, Math.Min(location.X, right - MenuWidth));
            int y = location.Y + 5 + height <= bottom ? location.Y + 5 : location.Y - height - 5;
            y = Math.Max(firstVisible.Y, Math.Min(y, bottom - height));
            menuSelection = (int)activeTool;
            wheelRemainder = 0;
            toolMenu = new Rectangle(x, y, MenuWidth, height);
            surface.Cursor = Cursors.Default;
            surface.Invalidate(toolMenu);
        }

        private void CloseToolMenu()
        {
            if (toolMenu.IsEmpty)
                return;
            Rectangle previous = toolMenu;
            toolMenu = Rectangle.Empty;
            surface.Cursor = activeTool == Tool.Text ? Cursors.IBeam : Cursors.Cross;
            surface.Invalidate(previous);
        }

        public bool PreFilterMessage(ref Message message)
        {
            if (toolMenu.IsEmpty)
                return false;

            const int mouseWheel = 0x020A;
            const int leftButtonDown = 0x0201;
            const int rightButtonDown = 0x0204;
            const int middleButtonDown = 0x0207;
            if (message.Msg == mouseWheel)
            {
                wheelRemainder += unchecked((short)(message.WParam.ToInt64() >> 16));
                int steps = wheelRemainder / 120;
                wheelRemainder %= 120;
                menuSelection = (menuSelection - steps % ToolNames.Length + ToolNames.Length) % ToolNames.Length;
                surface.Invalidate(toolMenu);
                return true;
            }

            if (message.HWnd != surface.Handle && (message.Msg == leftButtonDown ||
                message.Msg == rightButtonDown || message.Msg == middleButtonDown))
            {
                CloseToolMenu();
                return true;
            }
            return false;
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (!toolMenu.IsEmpty && (keyData == Keys.Enter || keyData == Keys.Escape))
            {
                if (keyData == Keys.Enter)
                    SelectTool((Tool)menuSelection);
                else
                    CloseToolMenu();
                return true;
            }
            if (textEditor != null && (keyData == Keys.Enter || keyData == Keys.Escape))
            {
                EndText(keyData == Keys.Enter);
                surface.Focus();
                return true;
            }
            if (dragging && keyData == Keys.Escape)
            {
                CancelDrag();
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }

        private void SurfaceMouseDown(object sender, MouseEventArgs e)
        {
            if (!toolMenu.IsEmpty)
            {
                if (e.Button == MouseButtons.Left && toolMenu.Contains(e.Location))
                    SelectTool((Tool)((e.Y - toolMenu.Y) / MenuRowHeight));
                else
                    CloseToolMenu();
                return;
            }

            surface.Focus();
            if (e.Button == MouseButtons.Right)
            {
                CancelDrag();
                OpenToolMenu(e.Location);
                return;
            }
            if (e.Button != MouseButtons.Left)
                return;
            if (activeTool == Tool.Text)
            {
                BeginText(e.Location);
                return;
            }

            dragStart = dragEnd = e.Location;
            samples.Clear();
            samples.Add(e.Location);
            dragging = true;
            surface.Capture = true;
        }

        private void SurfaceMouseMove(object sender, MouseEventArgs e)
        {
            if (!dragging)
                return;
            UpdateDrag(e.Location);
            surface.Invalidate();
        }

        private void UpdateDrag(Point point)
        {
            dragEnd = new Point(Math.Max(0, Math.Min(surface.Width - 1, point.X)),
                Math.Max(0, Math.Min(surface.Height - 1, point.Y)));
            if (activeTool == Tool.Arrow && dragEnd != samples[samples.Count - 1])
                samples.Add(dragEnd);
        }

        private void SurfaceMouseUp(object sender, MouseEventArgs e)
        {
            if (!dragging || e.Button != MouseButtons.Left)
                return;

            UpdateDrag(e.Location);
            if (activeTool == Tool.Box && Math.Abs(dragEnd.X - dragStart.X) >= 4 &&
                Math.Abs(dragEnd.Y - dragStart.Y) >= 4)
                diagram.Add(DiagramItem.Box(dragStart, dragEnd));
            if (activeTool == Tool.Arrow && DiagramItem.Distance(dragStart, dragEnd) >= 8)
                diagram.Add(DiagramItem.Arrow(dragStart, dragEnd));
            CancelDrag();
            RefreshDiagram();
        }

        private void CancelDrag()
        {
            if (!dragging)
                return;
            dragging = false;
            surface.Capture = false;
            samples.Clear();
            surface.Invalidate();
        }

        private void BeginText(Point location)
        {
            Point firstVisible = surface.PointToClient(viewport.PointToScreen(Point.Empty));
            int right = firstVisible.X + viewport.ClientSize.Width;
            int bottom = firstVisible.Y + viewport.ClientSize.Height;
            textEditor = new TextBox { Font = diagramFont, AccessibleName = "Kaavion teksti" };
            textEditor.Location = new Point(Math.Min(location.X, right - 100),
                Math.Min(location.Y, bottom - textEditor.PreferredHeight));
            textEditor.Width = Math.Min(420, right - textEditor.Left - 1);
            textEditor.LostFocus += delegate { EndText(false); };
            surface.Controls.Add(textEditor);
            textEditor.Focus();
        }

        private void EndText(bool commit)
        {
            if (textEditor == null)
                return;
            TextBox editor = textEditor;
            textEditor = null;
            string label = editor.Text.Trim();
            Point location = editor.Location;
            editor.Dispose();
            if (commit && label.Length > 0)
            {
                diagram.Add(DiagramItem.Text(location, label));
                RefreshDiagram();
            }
        }

        private void SaveImage()
        {
            using (var dialog = new SaveFileDialog
            {
                Filter = "PNG-kuva (*.png)|*.png", DefaultExt = "png", AddExtension = true,
                FileName = "kaavio.png", Title = "Tallenna kaavio kuvaksi"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    using (var image = new MemoryStream())
                    {
                        diagram.SavePng(image, surface.Size, diagramFont);
                        File.WriteAllBytes(dialog.FileName, image.ToArray());
                    }
                }
                catch (IOException ex)
                {
                    ShowSaveError(ex);
                }
                catch (UnauthorizedAccessException ex)
                {
                    ShowSaveError(ex);
                }
                catch (System.Runtime.InteropServices.ExternalException ex)
                {
                    ShowSaveError(ex);
                }
            }
        }

        private void ShowSaveError(Exception error)
        {
            MessageBox.Show(this, "Kuvan tallennus epäonnistui.\n\n" + error.Message,
                "Kaavioeditori", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Application.RemoveMessageFilter(this);
                EndText(false);
                diagramFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            using (var editor = new Editor())
                Application.Run(editor);
        }
    }
}
