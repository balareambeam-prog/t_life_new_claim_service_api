namespace t_life_new_claim_service_api.Models.Sms
{
    /// <summary>SmartComm (sc4msg) STATUS codes, from "SmartComm HTTP bulksms Service" (Service Error Code).</summary>
    public static class SmsProviderErrors
    {
        public const string Success = "0";

        /// <summary>Description in English and Thai, keyed by STATUS.</summary>
        private static readonly Dictionary<string, string> Descriptions = new(StringComparer.Ordinal)
        {
            ["500"] = "Service Error or Invalid Request Parameter (Service ที่เรียกไปไม่มีตัวตนอยู่จริง หรือ parameter ที่ส่งมาไม่ถูกต้อง)",
            ["501"] = "Incomplete Request (การร้องขอไม่สมบูรณ์)",
            ["502"] = "Authentication Failed - Invalid Account or Password (username หรือ password ไม่ถูกต้อง)",
            ["503"] = "Data Format Error (รูปแบบของข้อมูลไม่ถูกต้อง)",
            ["504"] = "Insufficient Balance (เครดิตที่มีอยู่ไม่พอส่ง หรือเครดิตหมดอายุการใช้งาน)",
            ["505"] = "Invalid Mobile No. (เบอร์มือถือไม่ถูกต้อง หรือไม่มีอยู่จริงในระบบ)",
            ["506"] = "Invalid Activation Key (รหัสสำหรับลงทะเบียนไม่ถูกต้อง)",
            ["507"] = "Sender Not Allowed (Sender ที่ใช้งานอยู่ไม่มีอยู่จริงในระบบ)",
        };

        /// <summary>
        /// Codes caused by our account or configuration, not by the request: every SMS fails until someone fixes it.
        /// </summary>
        private static readonly HashSet<string> AccountProblems = new(StringComparer.Ordinal) { "502", "504", "506", "507" };

        public static string Describe(string? status) => status switch
        {
            null or "" => "No STATUS in provider response (ไม่พบ STATUS ในคำตอบจาก provider)",
            Success => "OK",
            _ => Descriptions.TryGetValue(status, out var description)
                ? description
                : "Unknown provider error (ไม่ทราบความหมายของรหัสนี้)",
        };

        /// <summary>"504: Insufficient Balance (...)".</summary>
        public static string Format(string? status) => $"{(string.IsNullOrEmpty(status) ? "(none)" : status)}: {Describe(status)}";

        public static bool IsAccountProblem(string? status) => status is not null && AccountProblems.Contains(status);
    }
}
