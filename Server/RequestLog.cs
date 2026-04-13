using System;

namespace Server
{
    public class RequestLog
    {
        public DateTime Timestamp { get; set; }
        public string Method { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public int StatusCode { get; set; }
        public long ProcessingTimeMs { get; set; }
        public string RequestBody { get; set; } = string.Empty;
        public string ResponseBody { get; set; } = string.Empty;
    }
}