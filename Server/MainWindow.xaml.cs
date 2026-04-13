using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using LiveCharts;
using LiveCharts.Wpf;

namespace Server
{
    public partial class MainWindow : Window
    {
        private HttpServer? _server;
        private readonly DispatcherTimer _chartTimer;
        private readonly List<int> _minuteCounts = new();
        private DateTime _currentMinute;

        public MainWindow()
        {
            InitializeComponent();
            LoadChart.Visibility = Visibility.Visible;
            ChartSeries.Values = new ChartValues<int>();
            
            _chartTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            _chartTimer.Tick += UpdateChart;
            _currentMinute = DateTime.Now;
        }

        private async void StartServer_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(PortBox.Text, out int port))
            {
                MessageBox.Show("Введите корректный порт");
                return;
            }

            _server = new HttpServer();
            _server.OnRequestLogged += OnRequestLogged;
            _server.OnStatsUpdated += UpdateStats;

            await _server.StartAsync(port);
            
            StartBtn.IsEnabled = false;
            StopBtn.IsEnabled = true;
            StatusText.Text = $"🟢 Сервер запущен на порту {port}";
            _chartTimer.Start();
        }

        private void StopServer_Click(object sender, RoutedEventArgs e)
        {
            _server?.Stop();
            _chartTimer.Stop();
            StartBtn.IsEnabled = true;
            StopBtn.IsEnabled = false;
            StatusText.Text = "⚫ Сервер остановлен";
        }

        private void OnRequestLogged(RequestLog log)
        {
            Dispatcher.Invoke(() =>
            {
                var logEntry = $"[{log.Timestamp:HH:mm:ss}] {log.Method} {log.Url} → {log.StatusCode} ({log.ProcessingTimeMs}ms)";
                if (!string.IsNullOrEmpty(log.RequestBody) && log.RequestBody.Length > 100)
                    logEntry += $"\n    Body: {log.RequestBody[..100]}...";
                else if (!string.IsNullOrEmpty(log.RequestBody))
                    logEntry += $"\n    Body: {log.RequestBody}";

                LogsList.Items.Insert(0, logEntry);
                if (LogsList.Items.Count > 500) LogsList.Items.RemoveAt(LogsList.Items.Count - 1);
            });
        }

        private void UpdateStats()
        {
            Dispatcher.Invoke(() =>
            {
                if (_server == null) return;
                GetCountText.Text = _server.GetCount.ToString();
                PostCountText.Text = _server.PostCount.ToString();
                TotalText.Text = (_server.GetCount + _server.PostCount).ToString();
                
                var logs = _server.Logs;
                if (logs.Any())
                    AvgTimeText.Text = $"{logs.Average(l => l.ProcessingTimeMs):F0} мс";
            });
        }

     private void UpdateChart(object? sender, EventArgs e)
{
    if (_server == null) return;
    
    var now = DateTime.Now;
    var minuteKey = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);
    
    if (minuteKey != _currentMinute)
    {
        var count = _server.Logs.Count(l => l.Timestamp >= _currentMinute && l.Timestamp < minuteKey);
        _minuteCounts.Add(count);
        if (_minuteCounts.Count > 30) _minuteCounts.RemoveAt(0);
        
        ChartSeries.Values.Clear();
        foreach (var c in _minuteCounts)
            ChartSeries.Values.Add(c);
        
        // ДИНАМИЧЕСКИ УСТАНАВЛИВАЕМ МАКСИМУМ ОСИ Y
        if (_minuteCounts.Count > 0)
        {
            int maxValue = _minuteCounts.Max();
            // Устанавливаем максимум чуть выше пика
            ((LiveCharts.Wpf.Axis)LoadChart.AxisY[0]).MaxValue = maxValue + 2;
            ((LiveCharts.Wpf.Axis)LoadChart.AxisY[0]).MinValue = 0;
        }
        
        _currentMinute = minuteKey;
    }
}

        private void FilterChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (_server == null) return;
            
            var method = (MethodFilter.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content.ToString();
            var status = (StatusFilter.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content.ToString();
            
            var filtered = _server.Logs.AsEnumerable();
            
            if (method != "Все")
                filtered = filtered.Where(l => l.Method == method);
            
            if (status == "2xx (Успех)")
                filtered = filtered.Where(l => l.StatusCode >= 200 && l.StatusCode < 300);
            else if (status == "4xx (Ошибка клиента)")
                filtered = filtered.Where(l => l.StatusCode >= 400 && l.StatusCode < 500);
            else if (status == "5xx (Ошибка сервера)")
                filtered = filtered.Where(l => l.StatusCode >= 500);
            
            LogsList.Items.Clear();
            foreach (var log in filtered.OrderByDescending(l => l.Timestamp).Take(200))
            {
                LogsList.Items.Add($"[{log.Timestamp:HH:mm:ss}] {log.Method} {log.Url} → {log.StatusCode} ({log.ProcessingTimeMs}ms)");
            }
        }

        private void SaveLogs_Click(object sender, RoutedEventArgs e)
        {
            if (_server == null)
            {
                MessageBox.Show("Сервер не запущен");
                return;
            }
            
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Log files (*.txt)|*.txt|JSON files (*.json)|*.json",
                DefaultExt = ".txt",
                FileName = $"logs_{DateTime.Now:yyyyMMdd_HHmmss}"
            };
            
            if (dialog.ShowDialog() == true)
            {
                if (dialog.FileName.EndsWith(".json"))
                    _server.SaveLogsToFile(dialog.FileName);
                else
                    System.IO.File.WriteAllLines(dialog.FileName, LogsList.Items.Cast<string>());
                
                MessageBox.Show($"Логи сохранены в {dialog.FileName}");
            }
        }

        private void ClearLogs_Click(object sender, RoutedEventArgs e)
        {
            _server?.ClearLogs();
            LogsList.Items.Clear();
            _minuteCounts.Clear();
            ChartSeries.Values.Clear();
        }
    }
}