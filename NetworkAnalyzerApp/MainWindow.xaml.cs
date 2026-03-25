using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Newtonsoft.Json;

namespace NetworkAnalyzerApp
{
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<NetworkInterfaceInfoModel> _interfaces = new ObservableCollection<NetworkInterfaceInfoModel>();
        private readonly ObservableCollection<UrlHistoryItem> _history = new ObservableCollection<UrlHistoryItem>();

        private readonly string _historyFilePath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "url_history.json");

        public MainWindow()
        {
            InitializeComponent();

            InterfacesListBox.ItemsSource = _interfaces;
            HistoryListBox.ItemsSource = _history;

            LoadInterfaces();
            LoadHistory();
        }

        private void LoadInterfaces()
        {
            _interfaces.Clear();

            var networkInterfaces = NetworkInterface.GetAllNetworkInterfaces();

            foreach (var ni in networkInterfaces)
            {
                var ipProps = ni.GetIPProperties();

                var unicast = ipProps.UnicastAddresses
                    .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);

                string ip = unicast != null ? unicast.Address.ToString() : "Нет";
                string mask = (unicast != null && unicast.IPv4Mask != null) ? unicast.IPv4Mask.ToString() : "Нет";
                string mac = FormatMacAddress(ni.GetPhysicalAddress());
                string status = ni.OperationalStatus.ToString();
                string speed = (ni.Speed / 1000000) + " Мбит/с";
                string type = ni.NetworkInterfaceType.ToString();

                _interfaces.Add(new NetworkInterfaceInfoModel
                {
                    Name = ni.Name,
                    Description = ni.Description,
                    IpAddress = ip,
                    SubnetMask = mask,
                    MacAddress = mac,
                    Status = status,
                    Speed = speed,
                    InterfaceType = type
                });
            }
        }

        private void DisplayInterfaceInfo(NetworkInterfaceInfoModel info)
        {
            if (info == null) return;

            NameTextBlock.Text = info.Name;
            DescriptionTextBlock.Text = info.Description;
            IpTextBlock.Text = info.IpAddress;
            MaskTextBlock.Text = info.SubnetMask;
            MacTextBlock.Text = info.MacAddress;
            StatusTextBlock.Text = info.Status;
            SpeedTextBlock.Text = info.Speed;
            TypeTextBlock.Text = info.InterfaceType;
        }

        private static string FormatMacAddress(PhysicalAddress address)
        {
            byte[] bytes = address.GetAddressBytes();
            return bytes.Length == 0
                ? "Нет"
                : string.Join(":", bytes.Select(b => b.ToString("X2")));
        }

        private async void AnalyzeUrl_Click(object sender, RoutedEventArgs e)
        {
            string input = UrlTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(input))
            {
                MessageBox.Show("Введите URL.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Uri uri;
            if (!Uri.TryCreate(input, UriKind.Absolute, out uri))
            {
                MessageBox.Show("Некорректный URL.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            SchemeTextBlock.Text = uri.Scheme;
            HostTextBlock.Text = uri.Host;
            PortTextBlock.Text = uri.IsDefaultPort ? "Порт по умолчанию" : uri.Port.ToString();
            PathTextBlock.Text = uri.AbsolutePath;
            QueryTextBlock.Text = string.IsNullOrEmpty(uri.Query) ? "Нет" : uri.Query;
            FragmentTextBlock.Text = string.IsNullOrEmpty(uri.Fragment) ? "Нет" : uri.Fragment;

            AddressTypeTextBlock.Text = await GetAddressTypeAsync(uri.Host);
            PingTextBlock.Text = await PingHostAsync(uri.Host);
            DnsTextBlock.Text = await GetDnsInfoAsync(uri.Host);

            ResultTextBlock.Text = "Анализ выполнен успешно";

            AddToHistory(input);
        }

        private async Task<string> PingHostAsync(string host)
        {
            try
            {
                using (Ping ping = new Ping())
                {
                    PingReply reply = await ping.SendPingAsync(host, 3000);

                    if (reply.Status == IPStatus.Success)
                        return "Хост доступен, время = " + reply.RoundtripTime + " мс";

                    return "Хост недоступен: " + reply.Status;
                }
            }
            catch (Exception ex)
            {
                return "Ошибка ping: " + ex.Message;
            }
        }

        private async Task<string> GetDnsInfoAsync(string host)
        {
            try
            {
                IPHostEntry entry = await Dns.GetHostEntryAsync(host);

                var addresses = entry.AddressList
                    .Select(a => a.ToString())
                    .ToList();

                if (addresses.Count == 0)
                    return "IP-адреса не найдены";

                return string.Join(", ", addresses);
            }
            catch (Exception ex)
            {
                return "Ошибка DNS: " + ex.Message;
            }
        }

        private async Task<string> GetAddressTypeAsync(string host)
        {
            try
            {
                IPAddress[] addresses = await Dns.GetHostAddressesAsync(host);

                var ipv4 = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);

                if (ipv4 == null)
                    return "Не удалось определить IPv4-адрес";

                if (IPAddress.IsLoopback(ipv4))
                    return "Loopback";

                byte[] bytes = ipv4.GetAddressBytes();

                if (bytes[0] == 10 ||
                    (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                    (bytes[0] == 192 && bytes[1] == 168))
                {
                    return "Локальный (private)";
                }

                return "Публичный (public)";
            }
            catch (Exception ex)
            {
                return "Ошибка определения типа адреса: " + ex.Message;
            }
        }

        private void AddToHistory(string url)
        {
            if (_history.Any(h => h.Url.Equals(url, StringComparison.OrdinalIgnoreCase)))
                return;

            _history.Insert(0, new UrlHistoryItem
            {
                Url = url,
                CheckedAt = DateTime.Now
            });

            SaveHistory();
        }

        private void SaveHistory()
        {
            try
            {
                var list = _history.ToList();
                string json = JsonConvert.SerializeObject(list, Formatting.Indented);
                File.WriteAllText(_historyFilePath, json);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка сохранения истории: " + ex.Message);
            }
        }

        private void LoadHistory()
        {
            try
            {
                if (!File.Exists(_historyFilePath))
                    return;

                string json = File.ReadAllText(_historyFilePath);
                var items = JsonConvert.DeserializeObject<List<UrlHistoryItem>>(json);

                if (items == null)
                    return;

                _history.Clear();
                foreach (var item in items.OrderByDescending(x => x.CheckedAt))
                    _history.Add(item);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки истории: " + ex.Message);
            }
        }

        private void RefreshInterfaces_Click(object sender, RoutedEventArgs e)
        {
            LoadInterfaces();
        }

        private void InterfacesListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = InterfacesListBox.SelectedItem as NetworkInterfaceInfoModel;
            if (selected != null)
                DisplayInterfaceInfo(selected);
        }

        private void ClearResults_Click(object sender, RoutedEventArgs e)
        {
            SchemeTextBlock.Text = "";
            HostTextBlock.Text = "";
            PortTextBlock.Text = "";
            PathTextBlock.Text = "";
            QueryTextBlock.Text = "";
            FragmentTextBlock.Text = "";
            PingTextBlock.Text = "";
            DnsTextBlock.Text = "";
            AddressTypeTextBlock.Text = "";
            ResultTextBlock.Text = "";
        }

        private void ClearHistory_Click(object sender, RoutedEventArgs e)
        {
            _history.Clear();
            SaveHistory();
        }

        private void HistoryListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var item = HistoryListBox.SelectedItem as UrlHistoryItem;
            if (item != null)
            {
                UrlTextBox.Text = item.Url;
            }
        }
    }

    public class NetworkInterfaceInfoModel
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public string IpAddress { get; set; }
        public string SubnetMask { get; set; }
        public string MacAddress { get; set; }
        public string Status { get; set; }
        public string Speed { get; set; }
        public string InterfaceType { get; set; }

        public string DisplayName
        {
            get { return Name + " (" + IpAddress + ")"; }
        }
    }

    public class UrlHistoryItem
    {
        public string Url { get; set; }
        public DateTime CheckedAt { get; set; }

        public string DisplayText
        {
            get { return CheckedAt.ToString("dd.MM.yyyy HH:mm:ss") + " — " + Url; }
        }
    }
}