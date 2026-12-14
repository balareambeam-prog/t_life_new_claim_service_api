namespace t_life_new_claim_service_api.Data.Entities
{
    /// <summary>One OTP sent to a recipient. All dates are UTC.</summary>
    public class SendOtp
    {
        public Guid OtpId { get; set; }
        public string OtpTo { get; set; } = string.Empty;

        /// <summary>HMAC-SHA256 of the OTP code (the code itself is never stored).</summary>
        public string OtpCodeHash { get; set; } = string.Empty;

        public string? RefCode { get; set; }
        public int? OtpType { get; set; }
        public string Channel { get; set; } = "Phone";
        public bool IsUsed { get; set; }
        public bool IsVerify { get; set; }
        public int Attempts { get; set; }

        /// <summary>Set when wrong attempts reach the limit; no new OTP can be sent to OtpTo until then.</summary>
        public DateTime? LockedUntil { get; set; }

        public Guid? UserId { get; set; }
        public string CreateBy { get; set; } = "System";
        public DateTime CreatedDate { get; set; }
        public DateTime ExpiresDate { get; set; }
        public DateTime? UpdateDate { get; set; }

        /// <summary>Optimistic concurrency token: stops two parallel verifies both succeeding.</summary>
        public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
    }
}
