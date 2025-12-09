namespace ClientServices.Models
{
    public class TransferObject
    {
        public bool status { get; set; }
        public object data { get; set; }
        public MessageObject messageObject { get; set; }

        public TransferObject()
        {
            status = true;
            messageObject = new MessageObject();
        }
    }

    public class TransferObject<T>
    {
        public bool status { get; set; }
        public T data { get; set; }
        public MessageObject messageObject { get; set; }

        public TransferObject()
        {
            status = true;
            messageObject = new MessageObject();
        }
    }

    public class MessageObject
    {
        public string code { get; set; }
        public string language { get; set; }
        public string message { get; set; }
        public string messageDetail { get; set; }
        public string messageType { get; set; }
        public string logId { get; set; }
        public string transactionId { get; set; }

        public MessageObject()
        {
            code = string.Empty;
            message = string.Empty;
            messageDetail = string.Empty;
            messageType = string.Empty;
            logId = string.Empty;
            transactionId = string.Empty;
        }
    }
}
