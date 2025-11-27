using System;
using System.IO;
using System.IO.Ports;
using System.ServiceProcess;
using System.Threading.Tasks;
using System.Net.Http;
using System.Text;
using System.Diagnostics;

namespace RFIDBridgeService
{
    public partial class Service1 : ServiceBase
    {
        private SerialPort _serialPort;
        private readonly HttpClient _httpClient;
        private string _lastRFID = "";
        private bool _isConnected = false;

        public Service1()
        {
            InitializeComponent();
            _httpClient = new HttpClient();
            _httpClient.BaseAddress = new Uri("http://localhost:44320/"); // Your IIS Express port
            _httpClient.Timeout = TimeSpan.FromSeconds(30);
        }

        protected override void OnStart(string[] args)
        {
            LogMessage("RFID Service Starting...");
            InitializeSerialPort();
        }

        protected override void OnStop()
        {
            LogMessage("RFID Service Stopping...");
            _serialPort?.Close();
            _serialPort?.Dispose();
            _httpClient?.Dispose();
        }

        private void InitializeSerialPort()
        {
            try
            {
                string[] ports = SerialPort.GetPortNames();
                LogMessage($"Available COM ports: {string.Join(", ", ports)}");

                if (ports.Length == 0)
                {
                    LogError("No COM ports found!");
                    return;
                }

                foreach (string portName in ports)
                {
                    try
                    {
                        _serialPort = new SerialPort(portName)
                        {
                            BaudRate = 9600, // Changed to 9600 (more common for Arduino)
                            Parity = Parity.None,
                            DataBits = 8,
                            StopBits = StopBits.One,
                            Handshake = Handshake.None,
                            ReadTimeout = 5000,
                            WriteTimeout = 5000
                        };

                        _serialPort.DataReceived += DataReceivedHandler;
                        _serialPort.Open();

                        LogMessage($"Connected to {portName} at 9600 baud");
                        _isConnected = true;

                        Task.Delay(2000).ContinueWith(t => SendTestCommand());
                        break;
                    }
                    catch (Exception ex)
                    {
                        LogError($"Failed to connect to {portName}: {ex.Message}");
                        _serialPort?.Dispose();
                        _serialPort = null;
                    }
                }

                if (!_isConnected)
                {
                    LogError("Could not connect to any COM port");
                }
            }
            catch (Exception ex)
            {
                LogError($"InitializeSerialPort error: {ex.Message}");
            }
        }

        private void SendTestCommand()
        {
            try
            {
                if (_serialPort?.IsOpen == true)
                {
                    _serialPort.WriteLine("TEST");
                    LogMessage("Sent TEST command to Arduino");
                }
            }
            catch (Exception ex)
            {
                LogError($"SendTestCommand error: {ex.Message}");
            }
        }

        private void DataReceivedHandler(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                string data = _serialPort.ReadLine().Trim();
                LogMessage($"Raw data received: {data}");

                // Handle different RFID data formats
                if (data.StartsWith("RFID:") || data.StartsWith("RFID Tag:") || data.StartsWith("Tag:"))
                {
                    string rfidTag = ExtractRFIDFromData(data);
                    if (!string.IsNullOrEmpty(rfidTag) && _lastRFID != rfidTag)
                    {
                        _lastRFID = rfidTag;
                        LogMessage($"Processing RFID: {rfidTag}");
                        Task.Run(() => ProcessRFIDTag(rfidTag));
                    }
                }
                else if (data.Length == 8 || data.Length == 10) // Common RFID tag lengths
                {
                    // Assume it's just the RFID tag without prefix
                    if (_lastRFID != data)
                    {
                        _lastRFID = data;
                        LogMessage($"Processing RFID (raw): {data}");
                        Task.Run(() => ProcessRFIDTag(data));
                    }
                }
                else
                {
                    LogMessage($"Other data: {data}");
                }
            }
            catch (System.TimeoutException)
            {
                // Normal for ReadTimeout
            }
            catch (Exception ex)
            {
                LogError($"DataReceivedHandler error: {ex.Message}");
            }
        }

        private string ExtractRFIDFromData(string data)
        {
            // Handle different RFID data formats
            if (data.StartsWith("RFID:"))
                return data.Substring(5).Trim();
            else if (data.StartsWith("RFID Tag:"))
                return data.Substring(9).Trim();
            else if (data.StartsWith("Tag:"))
                return data.Substring(4).Trim();
            else
                return data.Trim();
        }

        private async Task ProcessRFIDTag(string rfidTag)
        {
            try
            {
                var payload = new
                {
                    RFIDTag = rfidTag,
                    ScanTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                };

                string json = Newtonsoft.Json.JsonConvert.SerializeObject(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                LogMessage($"Sending RFID {rfidTag} to server at RFID/Scan...");

                var response = await _httpClient.PostAsync("RFID/Scan", content);

                if (response.IsSuccessStatusCode)
                {
                    string responseContent = await response.Content.ReadAsStringAsync();
                    LogMessage($"RFID {rfidTag} processed successfully: {responseContent}");
                }
                else
                {
                    LogError($"Server returned error: {response.StatusCode}");
                    LogError($"Response: {await response.Content.ReadAsStringAsync()}");
                }
            }
            catch (Exception ex)
            {
                LogError($"ProcessRFIDTag error: {ex.Message}");
            }
        }

        private void LogMessage(string message)
        {
            try
            {
                string logDir = @"C:\RFIDService";
                if (!Directory.Exists(logDir))
                    Directory.CreateDirectory(logDir);

                string logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - INFO: {message}";
                File.AppendAllText(Path.Combine(logDir, "log.txt"), logEntry + Environment.NewLine);

                // Also log to Windows Event Viewer
                EventLog.WriteEntry("RFIDService", message, EventLogEntryType.Information);
            }
            catch (Exception)
            {
                // Ignore - file logging failed
            }
        }

        private void LogError(string error)
        {
            try
            {
                string logDir = @"C:\RFIDService";
                if (!Directory.Exists(logDir))
                    Directory.CreateDirectory(logDir);

                string logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - ERROR: {error}";
                File.AppendAllText(Path.Combine(logDir, "errors.txt"), logEntry + Environment.NewLine);

                // Also log to Windows Event Viewer
                EventLog.WriteEntry("RFIDService", error, EventLogEntryType.Error);
            }
            catch (Exception)
            {
                // Ignore - file logging failed
            }
        }
    }
}