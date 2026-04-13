using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Server
{
    public class HttpServer : IDisposable
    {
        private HttpListener? _listener;
        private CancellationTokenSource? _cts;
        private readonly ConcurrentBag<RequestLog> _logs = new();
        private int _getCount, _postCount;
        private readonly object _statsLock = new();

        public event Action<RequestLog>? OnRequestLogged;
        public event Action? OnStatsUpdated;

        public int GetCount { get { lock (_statsLock) return _getCount; } }
        public int PostCount { get { lock (_statsLock) return _postCount; } }
        public IReadOnlyList<RequestLog> Logs => _logs.ToList();

        public async Task StartAsync(int port)
        {
            if (_listener != null) Stop();

            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://*:{port}/");
            _listener.Prefixes.Add($"http://localhost:{port}/");
            _listener.Start();

            _cts = new CancellationTokenSource();

            _ = Task.Run(() => ListenAsync(_cts.Token));
        }

        private async Task ListenAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested && _listener != null && _listener.IsListening)
            {
                try
                {
                    var context = await _listener.GetContextAsync().WaitAsync(token);
                    _ = Task.Run(() => ProcessRequestAsync(context, token), token);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { Console.WriteLine($"Listen error: {ex.Message}"); }
            }
        }

        private async Task ProcessRequestAsync(HttpListenerContext context, CancellationToken token)
        {
            var stopwatch = Stopwatch.StartNew();
            var log = new RequestLog
            {
                Timestamp = DateTime.Now,
                Method = context.Request.HttpMethod,
                Url = context.Request.Url?.ToString() ?? "",
                StatusCode = 200
            };

            try
            {
                string responseText = "";
                
                if (log.Method == "GET")
                {
                    responseText = HandleGetRequest(context.Request);
                    lock (_statsLock) _getCount++;
                }
                else if (log.Method == "POST")
                {
                    using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
                    log.RequestBody = await reader.ReadToEndAsync(token);
                    responseText = HandlePostRequest(log.RequestBody);
                    lock (_statsLock) _postCount++;
                }
                else
                {
                    responseText = "Method not supported";
                    log.StatusCode = 405;
                }

                stopwatch.Stop();
                log.ProcessingTimeMs = stopwatch.ElapsedMilliseconds;
                log.ResponseBody = responseText.Length > 500 ? responseText[..500] + "..." : responseText;

                var buffer = Encoding.UTF8.GetBytes(responseText);
                context.Response.ContentType = "application/json";
                context.Response.ContentLength64 = buffer.Length;
                context.Response.StatusCode = log.StatusCode;
                await context.Response.OutputStream.WriteAsync(buffer, token);
            }
            catch (Exception ex)
            {
                log.StatusCode = 500;
                log.ResponseBody = ex.Message;
                context.Response.StatusCode = 500;
                var buffer = Encoding.UTF8.GetBytes($"Error: {ex.Message}");
                await context.Response.OutputStream.WriteAsync(buffer, token);
            }
            finally
            {
                context.Response.Close();
                _logs.Add(log);
                OnRequestLogged?.Invoke(log);
                OnStatsUpdated?.Invoke();
            }
        }

        private string HandleGetRequest(HttpListenerRequest request)
        {
            return JsonConvert.SerializeObject(new
            {
                message = "GET request received",
                timestamp = DateTime.Now,
                query = request.QueryString?.ToString() ?? ""
            }, Formatting.Indented);
        }

        private string HandlePostRequest(string body)
        {
            return JsonConvert.SerializeObject(new
            {
                message = "POST request received",
                timestamp = DateTime.Now,
                receivedData = body
            }, Formatting.Indented);
        }

        public void Stop()
        {
            _cts?.Cancel();
            if (_listener != null)
            {
                _listener.Stop();
                _listener.Close();
            }
            _listener = null;
        }

        public void SaveLogsToFile(string path)
        {
            var json = JsonConvert.SerializeObject(_logs.ToList(), Formatting.Indented);
            File.WriteAllText(path, json);
        }

        public void ClearLogs()
        {
            _logs.Clear();
            lock (_statsLock)
            {
                _getCount = 0;
                _postCount = 0;
            }
            OnStatsUpdated?.Invoke();
        }

        public void Dispose()
        {
            Stop();
            _cts?.Dispose();
        }
    }
}