using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("BMP to JPEG Compressor")]
[assembly: AssemblyProduct("BMP to JPEG Compressor")]
[assembly: AssemblyCompany("BowenXu0608")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace JpegCompressor
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainWindow());
        }
    }

    internal sealed class CompressionResult
    {
        internal readonly long InputBytes;
        internal readonly byte[] Jpeg;

        internal CompressionResult(long inputBytes, byte[] jpeg)
        {
            InputBytes = inputBytes;
            Jpeg = jpeg;
        }
    }

    internal static class Encoder
    {
        internal static CompressionResult Compress(string source, CancellationToken cancellation)
        {
            string work = Path.Combine(Path.GetTempPath(), "JpegCompressor-" + Guid.NewGuid().ToString("N"));
            string inputPath = Path.Combine(work, "input.bmp");
            string outputPath = Path.Combine(work, "Result.jpg");
            Directory.CreateDirectory(work);
            try
            {
                long inputBytes;
                using (var input = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    ValidateBitmap(input);
                    cancellation.ThrowIfCancellationRequested();
                    inputBytes = input.Length;
                    input.Position = 0;
                    using (var staged = File.Create(inputPath))
                        input.CopyTo(staged);
                }

                var start = new ProcessStartInfo
                {
                    FileName = Path.Combine(Path.GetDirectoryName(typeof(Encoder).Assembly.Location), "JpegEncoder.exe"),
                    Arguments = "input.bmp",
                    WorkingDirectory = work,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                cancellation.ThrowIfCancellationRequested();
                using (var process = Process.Start(start))
                using (cancellation.Register(() => Stop(process)))
                {
                    process.WaitForExit();
                    cancellation.ThrowIfCancellationRequested();
                    if (process.ExitCode != 0 || !File.Exists(outputPath))
                        throw new IOException("The JPEG encoder did not write an output file.");
                }

                return new CompressionResult(inputBytes, File.ReadAllBytes(outputPath));
            }
            finally
            {
                DeleteFile(inputPath);
                DeleteFile(outputPath);
                try { Directory.Delete(work); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static void ValidateBitmap(FileStream file)
        {
            if (file.Length < 54)
                throw new InvalidDataException();
            using (var header = new BinaryReader(file, System.Text.Encoding.UTF8, true))
            {
                if (header.ReadUInt16() != 0x4D42)
                    throw new InvalidDataException();
                file.Position = 10;
                uint offset = header.ReadUInt32();
                uint headerSize = header.ReadUInt32();
                int width = header.ReadInt32();
                int height = header.ReadInt32();
                ushort planes = header.ReadUInt16();
                ushort bitsPerPixel = header.ReadUInt16();
                uint compression = header.ReadUInt32();
                if (offset != 54 || headerSize != 40 || planes != 1 || bitsPerPixel != 24 || compression != 0 ||
                    width <= 0 || height <= 0 || width > 65535 || height > 65535)
                    throw new InvalidDataException();
                long rowBytes = (3L * width + 3) & ~3L;
                if (3L * width * height > int.MaxValue || offset + rowBytes * height > file.Length)
                    throw new InvalidDataException();
            }
        }

        private static void Stop(Process process)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
        }

        internal static void Save(string path, byte[] jpeg)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, jpeg);
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                DeleteFile(temporary);
            }
        }

        private static void DeleteFile(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal sealed class MainWindow : Form
    {
        private readonly bool chinese = Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName == "zh";
        private readonly Button open = new Button();
        private readonly Button save = new Button();
        private readonly PictureBox preview = new PictureBox();
        private readonly Label placeholder = new Label();
        private readonly Label status = new Label();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();

        private CompressionResult result;
        private string source;
        private bool encoding;
        private bool closeAfterEncoding;

        private string T(string en, string zh) { return chinese ? zh : en; }

        internal MainWindow()
        {
            Text = T("BMP to JPEG Compressor", "BMP 转 JPEG 压缩器");
            Icon = SystemIcons.Application;
            Font = new Font("Segoe UI", 10F);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(720, 520);
            MinimumSize = new Size(460, 350);
            BackColor = Color.White;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(20) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);

            var controls = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            open.Text = T("Open BMP…", "打开 BMP…");
            save.Text = T("Save JPEG…", "保存 JPEG…");
            foreach (Button button in new[] { open, save })
            {
                button.AutoSize = true;
                button.Padding = new Padding(10, 4, 10, 4);
                controls.Controls.Add(button);
            }
            save.Enabled = false;
            open.Click += async (sender, args) => await OpenPicker();
            save.Click += (sender, args) => SaveResult();
            layout.Controls.Add(controls, 0, 0);

            var frame = new Panel
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(243, 247, 244), Margin = new Padding(0, 12, 0, 12)
            };
            preview.Dock = placeholder.Dock = DockStyle.Fill;
            preview.SizeMode = PictureBoxSizeMode.Zoom;
            preview.Visible = false;
            placeholder.Text = T("Drop a 24-bit BMP here or click Open BMP.", "把 24 位 BMP 拖到这里，或点击“打开 BMP”。");
            placeholder.TextAlign = ContentAlignment.MiddleCenter;
            frame.Controls.Add(preview);
            frame.Controls.Add(placeholder);
            layout.Controls.Add(frame, 0, 1);

            status.AutoSize = true;
            status.Dock = DockStyle.Fill;
            status.Text = T("JPEG files are saved locally.", "JPEG 文件保存在本机。");
            layout.Controls.Add(status, 0, 2);

            foreach (Control surface in new Control[] { this, frame, placeholder, preview })
            {
                surface.AllowDrop = true;
                surface.DragEnter += (sender, args) =>
                {
                    if (!encoding && DropPath(args) != null)
                        args.Effect = DragDropEffects.Copy;
                };
                surface.DragDrop += async (sender, args) =>
                {
                    string path = DropPath(args);
                    if (!encoding && path != null)
                        await EncodeFile(path);
                };
            }
        }

        private static string DropPath(DragEventArgs args)
        {
            var paths = args.Data.GetData(DataFormats.FileDrop) as string[];
            return paths != null && paths.Length == 1 ? paths[0] : null;
        }

        private async Task OpenPicker()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = T("Bitmap files (*.bmp)|*.bmp", "位图文件 (*.bmp)|*.bmp");
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    await EncodeFile(dialog.FileName);
            }
        }

        private async Task EncodeFile(string path)
        {
            encoding = true;
            open.Enabled = save.Enabled = false;
            result = null;
            SetPreview(null);
            status.Text = T("Compressing…", "正在压缩…");
            try
            {
                var encoded = await Task.Run(() => Encoder.Compress(path, lifetime.Token));
                lifetime.Token.ThrowIfCancellationRequested();
                using (var stream = new MemoryStream(encoded.Jpeg, false))
                using (var decoded = Image.FromStream(stream, false, true))
                    SetPreview(new Bitmap(decoded));
                result = encoded;
                source = path;
                status.Text = string.Format("{0} × {1}  |  {2} → {3}", preview.Image.Width, preview.Image.Height,
                    FormatBytes(result.InputBytes), FormatBytes(result.Jpeg.LongLength));
            }
            catch (InvalidDataException)
            {
                if (!closeAfterEncoding)
                    Report(T("Choose an uncompressed, bottom-up 24-bit BMP with a standard 54-byte header.",
                        "请选择未压缩、从底向上存储且带标准 54 字节头的 24 位 BMP。"));
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                if (!closeAfterEncoding)
                    Report(T("Could not compress this file.", "无法压缩此文件。") + Environment.NewLine + error.Message);
            }
            finally
            {
                encoding = false;
                if (closeAfterEncoding)
                    Close();
                else
                {
                    open.Enabled = true;
                    save.Enabled = result != null;
                }
            }
        }

        private void SaveResult()
        {
            if (result == null)
                return;
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = T("JPEG images (*.jpg; *.jpeg)|*.jpg;*.jpeg", "JPEG 图像 (*.jpg; *.jpeg)|*.jpg;*.jpeg");
                dialog.DefaultExt = "jpg";
                dialog.AddExtension = true;
                dialog.FileName = Path.GetFileNameWithoutExtension(source) + ".jpg";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                string extension = Path.GetExtension(dialog.FileName);
                if (!extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
                    !extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                {
                    Report(T("Use a .jpg or .jpeg filename.", "请使用 .jpg 或 .jpeg 文件名。"));
                    return;
                }
                try
                {
                    Encoder.Save(dialog.FileName, result.Jpeg);
                    status.Text = T("Saved ", "已保存 ") + Path.GetFileName(dialog.FileName);
                }
                catch (Exception error)
                {
                    Report(T("Could not save the JPEG.", "无法保存 JPEG。") + Environment.NewLine + error.Message);
                }
            }
        }

        private void SetPreview(Image image)
        {
            Image previous = preview.Image;
            preview.Image = image;
            if (previous != null)
                previous.Dispose();
            preview.Visible = image != null;
            placeholder.Visible = image == null;
        }

        private void Report(string message)
        {
            status.Text = T("Check the selected file or destination.", "请检查所选文件或保存位置。");
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string FormatBytes(long bytes)
        {
            return bytes >= 1048576 ? (bytes / 1048576.0).ToString("0.00") + " MiB"
                : (bytes / 1024.0).ToString("0.0") + " KiB";
        }

        protected override void OnFormClosing(FormClosingEventArgs args)
        {
            base.OnFormClosing(args);
            if (!encoding)
                return;
            args.Cancel = true;
            closeAfterEncoding = true;
            lifetime.Cancel();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SetPreview(null);
                lifetime.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
