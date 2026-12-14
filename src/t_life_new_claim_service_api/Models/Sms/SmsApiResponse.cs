namespace t_life_new_claim_service_api.Models.Sms
{
    /// <summary>Parsed body of the SMS provider (sc4msg) response: KEY=VALUE per line.</summary>
    public class SmsApiResponse
    {
        public string? Status { get; set; }
        public string? MessageId { get; set; }
        public string? TaskId { get; set; }
        public string? End { get; set; }

        public static SmsApiResponse Parse(string? apiResponse)
        {
            var result = new SmsApiResponse();
            if (string.IsNullOrWhiteSpace(apiResponse))
                return result;

            foreach (var line in apiResponse.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var keyValue = line.Split('=', 2);
                if (keyValue.Length != 2)
                    continue;

                var value = keyValue[1].Trim();
                switch (keyValue[0].Trim().ToUpperInvariant())
                {
                    case "STATUS": result.Status = value; break;
                    case "MESSAGE_ID": result.MessageId = value; break;
                    case "TASK_ID": result.TaskId = value; break;
                    case "END": result.End = value; break;
                }
            }

            return result;
        }
    }
}
