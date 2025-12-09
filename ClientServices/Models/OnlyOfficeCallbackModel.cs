namespace ClientServices.Models
{
    public class OnlyOfficeCallbackModel
    {
        public int? status { get; set; }
        public string? url { get; set; }
        public string? key { get; set; }
        public string? changesurl { get; set; }
        public string? filetype { get; set; }
        public string? lastsave { get; set; }
        public HistoryInfo? history { get; set; }
        public List<string>? users { get; set; }
        public List<ActionInfo>? actions { get; set; }
        public string[]? actionslog { get; set; }
        public string? error { get; set; }
        public string? token { get; set; }
    }

    public class ActionInfo
    {
        public int? type { get; set; }
        public string? userid { get; set; }
    }

    public class HistoryInfo
    {
        public object? changes { get; set; }
        public string? serverVersion { get; set; }
    }

    public class SaveFileRequestModel
    {
        public string fileId { get; set; }
        public string url { get; set; }
        public int type { get; set; } // 1: incoming, 2: outgoing

        public CerDto[]? lstCers { get; set; }

        public string? token { get; set; }
        public dynamic? data { get; set; }
    }


public class CerDto
{
    public string? cn { get; set; }
    public string? data { get; set; }
}
}
