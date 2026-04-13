using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Newtonsoft.Json;

namespace Client
{
    public partial class MainWindow : Window
    {
        private readonly HttpClient _httpClient;

        public MainWindow()
        {
            InitializeComponent();
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(30);
            
            // Устанавливаем JSON тело в коде, а не в XAML
            BodyBox.Text = @"{
  ""title"": ""Пример запроса"",
  ""body"": ""Тестовые данные"",
  ""userId"": 1
}";
        }

        private async void SendRequest_Click(object sender, RoutedEventArgs e)
        {
            await SendRequestAsync();
        }

        private async void TestGet_Click(object sender, RoutedEventArgs e)
        {
            UrlBox.Text = "https://jsonplaceholder.typicode.com/posts/1";
            MethodBox.SelectedIndex = 0;
            await SendRequestAsync();
        }

        private async Task SendRequestAsync()
        {
            string url = UrlBox.Text.Trim();
            if (string.IsNullOrEmpty(url))
            {
                ResponseBox.Text = "❌ Ошибка: введите URL";
                return;
            }

            SendBtn.IsEnabled = false;
            ResponseBox.Text = "⏳ Отправка запроса...";
            InfoText.Text = $"Отправка {MethodBox.Text} на {url}";

            try
            {
                HttpResponseMessage response;
                
                if (MethodBox.SelectedIndex == 0) // GET
                {
                    response = await _httpClient.GetAsync(url);
                }
                else // POST
                {
                    string jsonBody = BodyBox.Text;
                    if (string.IsNullOrWhiteSpace(jsonBody))
                    {
                        ResponseBox.Text = "❌ Ошибка: введите JSON тело для POST запроса";
                        SendBtn.IsEnabled = true;
                        return;
                    }
                    
                    if (!IsValidJson(jsonBody))
                    {
                        ResponseBox.Text = "❌ Ошибка: неверный JSON формат\n\nПример валидного JSON:\n{\n  \"key\": \"value\"\n}";
                        SendBtn.IsEnabled = true;
                        return;
                    }
                    
                    var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                    response = await _httpClient.PostAsync(url, content);
                }

                string responseBody = await response.Content.ReadAsStringAsync();
                string statusIcon = response.IsSuccessStatusCode ? "✅" : "❌";
                
                ResponseBox.Text = $"{statusIcon} Статус: {(int)response.StatusCode} {response.StatusCode}\n\n" +
                                   $"📦 Ответ:\n{FormatJson(responseBody)}";
                
                InfoText.Text = $"Запрос выполнен";
            }
            catch (HttpRequestException ex)
            {
                ResponseBox.Text = $"❌ Ошибка HTTP: {ex.Message}\n\nПроверь:\n- Запущен ли сервер\n- Правильный ли порт\n- Доступен ли URL";
                InfoText.Text = "Ошибка соединения";
            }
            catch (TaskCanceledException)
            {
                ResponseBox.Text = "⏰ Таймаут: сервер не ответил за 30 секунд";
            }
            catch (Exception ex)
            {
                ResponseBox.Text = $"💥 Ошибка: {ex.Message}";
            }
            finally
            {
                SendBtn.IsEnabled = true;
            }
        }

        private bool IsValidJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                var obj = JsonConvert.DeserializeObject(json);
                return obj != null;
            }
            catch
            {
                return false;
            }
        }

        private string FormatJson(string json)
        {
            try
            {
                var obj = JsonConvert.DeserializeObject(json);
                return JsonConvert.SerializeObject(obj, Formatting.Indented);
            }
            catch
            {
                return json.Length > 500 ? json[..500] + "..." : json;
            }
        }
    }
}