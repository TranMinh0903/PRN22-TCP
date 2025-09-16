using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

class Server
{
    static async Task Main(string[] args)
    {
        
        IPAddress ipAddress = IPAddress.Any;
        int port = 9999;
        TcpListener listener = new TcpListener(ipAddress, port);

        try
        {
            listener.Start();
            Console.WriteLine($"Server da khoi dong tai {listener.LocalEndpoint}. Dang cho Client ket noi...");

            while (true)
            {
                TcpClient client = await listener.AcceptTcpClientAsync();
                Console.WriteLine($"Client da ket noi tu: {client.Client.RemoteEndPoint}");

                _ = HandleClientAsync(client);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Loi server: {ex.Message}");
        }
        finally
        {
            listener.Stop();
        }
    }

    static async Task HandleClientAsync(TcpClient client)
    {
        NetworkStream stream = client.GetStream();
        try
        {
            while (true)
            {
                
                byte[] commandBuffer = await ReadExactlyAsync(stream, 1);
                if (commandBuffer.Length == 0) break; 
                byte command = commandBuffer[0];

                if (command == 1) 
                {
                    
                    byte[] lengthBuffer = await ReadExactlyAsync(stream, 4);
                    int messageLength = BitConverter.ToInt32(lengthBuffer, 0);

                    
                    byte[] messageBytes = await ReadExactlyAsync(stream, messageLength);
                    string message = Encoding.UTF8.GetString(messageBytes);
                    Console.WriteLine($"Nhan tin nhan: {message}");
                }
                else if (command == 2) 
                {
                
                    byte[] fileNameLengthBytes = await ReadExactlyAsync(stream, 4);
                    int fileNameLength = BitConverter.ToInt32(fileNameLengthBytes, 0);

                    // Đọc tên file
                    byte[] fileNameBytes = await ReadExactlyAsync(stream, fileNameLength);
                    string fileName = Encoding.UTF8.GetString(fileNameBytes);

                  
                    byte[] fileSizeBytes = await ReadExactlyAsync(stream, 8);
                    long fileSize = BitConverter.ToInt64(fileSizeBytes, 0);

                    Console.WriteLine($"Dang nhan file: {fileName} ({fileSize} bytes)");

                    string savePath = Path.Combine(Environment.CurrentDirectory, "ReceivedFiles");
                    Directory.CreateDirectory(savePath);
                    string fullFilePath = Path.Combine(savePath, fileName);

                    using (FileStream fileStream = new FileStream(fullFilePath, FileMode.Create, FileAccess.Write))
                    {
                        byte[] buffer = new byte[8192];
                        long totalBytesRead = 0;
                        while (totalBytesRead < fileSize)
                        {
                            int bytesToRead = (int)Math.Min(buffer.Length, fileSize - totalBytesRead);
                            int bytesRead = await stream.ReadAsync(buffer, 0, bytesToRead);
                            if (bytesRead == 0) break;

                            await fileStream.WriteAsync(buffer, 0, bytesRead);
                            totalBytesRead += bytesRead;
                        }
                    }
                    Console.WriteLine("Nhan file thanh cong!");
                }
            }
        }
        catch (IOException)
        {
            Console.WriteLine("Client da ngat ket noi.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Loi khi xu ly client: {ex.Message}");
        }
        finally
        {
            client.Close();
        }
    }

    static async Task<byte[]> ReadExactlyAsync(NetworkStream stream, int count)
    {
        if (count <= 0) return Array.Empty<byte>();

        byte[] buffer = new byte[count];
        int offset = 0;
        while (offset < count)
        {
            int bytesRead = await stream.ReadAsync(buffer, offset, count - offset);
            if (bytesRead == 0)
            {
                
                throw new IOException("Connection closed prematurely.");
            }
            offset += bytesRead;
        }
        return buffer;
    }
}