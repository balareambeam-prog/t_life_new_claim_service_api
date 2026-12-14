using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Queries.Sms
{
    public interface IMessageOtpQuery
    {
        Task<SendOtp?> GetByIdAsync(Guid otpId, CancellationToken cancellationToken = default);

        /// <summary>Latest OTP for <paramref name="otpTo"/> that is still locked at <paramref name="nowUtc"/>.</summary>
        Task<SendOtp?> GetActiveLockAsync(string otpTo, DateTime nowUtc, CancellationToken cancellationToken = default);

        /// <summary>Marks every unused OTP for <paramref name="otpTo"/> as used.</summary>
        Task RevokeActiveAsync(string otpTo, DateTime nowUtc, CancellationToken cancellationToken = default);

        Task AddAsync(SendOtp otp, CancellationToken cancellationToken = default);

        /// <summary>Saves changes to a tracked OTP. Returns false if another request changed it first.</summary>
        Task<bool> UpdateAsync(SendOtp otp, CancellationToken cancellationToken = default);
    }
}
