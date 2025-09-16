using Microsoft.Win32;
using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace WpfClient
{
    public partial class MainWindow : Window
    {
        private TcpClient? client;
        private NetworkStream? stream;
        private readonly string _tempReceivedFilesPath;

        public MainWindow()
        {
            InitializeComponent();
            _tempReceivedFilesPath = Path.Combine(Path.GetTempPath(), "WpfClientReceivedFiles");
            Directory.CreateDirectory(_tempReceivedFilesPath);
        }

        private async void btnConnect_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                client = new TcpClient();
                await client.ConnectAsync(txtIpAddress.Text, int.Parse(txtPort.Text));
                stream = client.GetStream();
                lblStatus.Text = "Đã kết nối đến server!";
                btnConnect.IsEnabled = false;
                _ = Task.Run(ListenForMessagesAsync);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể kết nối đến server: {ex.Message}");
            }
        }

        private async void btnSendMessage_Click(object sender, RoutedEventArgs e)
        {
            if (stream == null) return;
            try
            {
                string message = txtMessage.Text;
                if (string.IsNullOrEmpty(message)) return;

                byte command = 1;
                byte[] messageBytes = Encoding.UTF8.GetBytes(message);
                byte[] lengthBytes = BitConverter.GetBytes(messageBytes.Length);

                await stream.WriteAsync(new[] { command }, 0, 1);
                await stream.WriteAsync(lengthBytes, 0, 4);
                await stream.WriteAsync(messageBytes, 0, messageBytes.Length);

                var item = new ChatItem { Content = $"Me: {message}", IsMessage = true };
                ChatListBox.Items.Add(item);
                ChatListBox.ScrollIntoView(item);
                txtMessage.Clear();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi gửi tin nhắn: {ex.Message}.");
                ResetToDisconnectedState();
            }
        }

        private async void btnSendFile_Click(object sender, RoutedEventArgs e)
        {
            if (stream == null) return;

            OpenFileDialog openFileDialog = new OpenFileDialog();
            if (openFileDialog.ShowDialog() != true) return;

            string filePath = openFileDialog.FileName;
            string fileName = Path.GetFileName(filePath);
            try
            {
                lblStatus.Text = $"Đang gửi file: {fileName}";
                var fileInfo = new FileInfo(filePath);
                long fileSize = fileInfo.Length;

                byte command = 2;
                byte[] fileNameBytes = Encoding.UTF8.GetBytes(fileName);
                byte[] fileNameLengthBytes = BitConverter.GetBytes(fileNameBytes.Length);
                byte[] fileSizeBytes = BitConverter.GetBytes(fileSize);

                await stream.WriteAsync(new[] { command }, 0, 1);
                await stream.WriteAsync(fileNameLengthBytes, 0, 4);
                await stream.WriteAsync(fileNameBytes, 0, fileNameBytes.Length);
                await stream.WriteAsync(fileSizeBytes, 0, 8);

                using (FileStream fileStream = fileInfo.OpenRead())
                {
                    await fileStream.CopyToAsync(stream);
                }
                lblStatus.Text = "Gửi file thành công!";

                var item = new ChatItem
                {
                    Content = filePath,
                    FileName = $"Me: {fileName}",
                    IsImage = IsImageFile(fileName),
                    IsFile = !IsImageFile(fileName),
                };
                ChatListBox.Items.Add(item);
                ChatListBox.ScrollIntoView(item);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi gửi file: {ex.Message}.");
                ResetToDisconnectedState();
            }
        }

        private async Task ListenForMessagesAsync()
        {
            if (stream == null) return;
            try
            {
                while (true)
                {
                    byte[] commandBuffer = await ReadExactlyAsync(stream, 1);
                    byte command = commandBuffer[0];

                    if (command == 1) // Nhận tin nhắn
                    {
                        byte[] lengthBuffer = await ReadExactlyAsync(stream, 4);
                        int messageLength = BitConverter.ToInt32(lengthBuffer, 0);
                        byte[] messageBytes = await ReadExactlyAsync(stream, messageLength);
                        string message = Encoding.UTF8.GetString(messageBytes);

                        Dispatcher.Invoke(() =>
                        {
                            var item = new ChatItem { Content = $"Server: {message}", IsMessage = true };
                            ChatListBox.Items.Add(item);
                            ChatListBox.ScrollIntoView(item);
                        });
                    }
                    else if (command == 2) // Nhận file
                    {
                        byte[] fileNameLengthBytes = await ReadExactlyAsync(stream, 4);
                        int fileNameLength = BitConverter.ToInt32(fileNameLengthBytes, 0);
                        byte[] fileNameBytes = await ReadExactlyAsync(stream, fileNameLength);
                        string fileName = Encoding.UTF8.GetString(fileNameBytes);

                        byte[] fileSizeBytes = await ReadExactlyAsync(stream, 8);
                        long fileSize = BitConverter.ToInt64(fileSizeBytes, 0);

                        string receivedFilePath = Path.Combine(_tempReceivedFilesPath, fileName);
                        using (FileStream fileStream = new FileStream(receivedFilePath, FileMode.Create, FileAccess.Write))
                        {
                            await CopyStreamAsync(stream, fileStream, fileSize);
                        }

                        Dispatcher.Invoke(() =>
                        {
                            var item = new ChatItem
                            {
                                Content = receivedFilePath,
                                FileName = $"Server: {fileName}",
                                IsImage = IsImageFile(fileName),
                                IsFile = !IsImageFile(fileName),
                            };
                            ChatListBox.Items.Add(item);
                            ChatListBox.ScrollIntoView(item);
                        });
                    }
                }
            }
            catch (Exception)
            {
                ResetToDisconnectedState();
            }
        }

        private bool IsImageFile(string fileName)
        {
            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            return ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif";
        }

        private void ResetToDisconnectedState()
        {
            if (Dispatcher.CheckAccess())
            {
                lblStatus.Text = "Đã ngắt kết nối. Vui lòng kết nối lại.";
                btnConnect.IsEnabled = true;
                stream?.Close();
                client?.Close();
                stream = null;
                client = null;
            }
            else
            {
                Dispatcher.Invoke(ResetToDisconnectedState);
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            try
            {
                if (Directory.Exists(_tempReceivedFilesPath))
                {
                    Directory.Delete(_tempReceivedFilesPath, true);
                }
            }
            catch { /* Ignore errors on exit */ }
            stream?.Close();
            client?.Close();
        }

        private async Task<byte[]> ReadExactlyAsync(NetworkStream stream, int count)
        {
            byte[] buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int bytesRead = await stream.ReadAsync(buffer, offset, count - offset);
                if (bytesRead == 0) throw new EndOfStreamException();
                offset += bytesRead;
            }
            return buffer;
        }

        private async Task CopyStreamAsync(Stream source, Stream destination, long count)
        {
            byte[] buffer = new byte[8192];
            long totalBytesRead = 0;
            while (totalBytesRead < count)
            {
                int bytesToRead = (int)Math.Min(buffer.Length, count - totalBytesRead);
                int bytesRead = await source.ReadAsync(buffer, 0, bytesToRead);
                if (bytesRead == 0) break;
                await destination.WriteAsync(buffer, 0, bytesRead);
                totalBytesRead += bytesRead;
            }
        }
    }
}