using System.Diagnostics;

namespace t_life_new_claim_service_api.Util
{
    public static class Masking
    {
        /// <summary>0812345678 -> 081***5678, for file logs.</summary>
        public static string MaskMobile(string? mobile)
        {
            if (string.IsNullOrEmpty(mobile)) return string.Empty;
            if (mobile.Length <= 7) return new string('*', mobile.Length);
            return string.Concat(mobile.AsSpan(0, 3), new string('*', mobile.Length - 7), mobile.AsSpan(mobile.Length - 4));
        }

        /// <summary>Strips spaces and dashes from a mobile number.</summary>
        public static string NormalizeMobile(string? mobile)
            => new((mobile ?? string.Empty).Where(c => char.IsDigit(c) || c == '+').ToArray());

        /// <summary>W3C trace id of the current request, shared by file logs, ApiLogs and SmsLogs.</summary>
        public static string? CurrentTraceId() => Activity.Current?.TraceId.ToString();
    }
}
