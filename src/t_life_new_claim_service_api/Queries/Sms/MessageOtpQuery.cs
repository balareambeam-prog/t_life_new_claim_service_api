using Microsoft.EntityFrameworkCore;
using t_life_new_claim_service_api.Data;
using t_life_new_claim_service_api.Data.Entities;

namespace t_life_new_claim_service_api.Queries.Sms
{
    public class MessageOtpQuery(ClaimServiceDbContext db) : IMessageOtpQuery
    {
        public Task<SendOtp?> GetByIdAsync(Guid otpId, CancellationToken cancellationToken = default)
            => db.SendOtps.FirstOrDefaultAsync(x => x.OtpId == otpId, cancellationToken);

        public Task<SendOtp?> GetActiveLockAsync(string otpTo, DateTime nowUtc, CancellationToken cancellationToken = default)
            => db.SendOtps.AsNoTracking()
                .Where(x => x.OtpTo == otpTo && x.LockedUntil != null && x.LockedUntil > nowUtc)
                .OrderByDescending(x => x.LockedUntil)
                .FirstOrDefaultAsync(cancellationToken);

        public async Task RevokeActiveAsync(string otpTo, DateTime nowUtc, CancellationToken cancellationToken = default)
        {
            var active = await db.SendOtps
                .Where(x => x.OtpTo == otpTo && !x.IsUsed)
                .ToListAsync(cancellationToken);

            if (active.Count == 0)
                return;

            foreach (var otp in active)
            {
                otp.IsUsed = true;
                otp.UpdateDate = nowUtc;
                otp.ConcurrencyStamp = Guid.NewGuid();
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another request changed one of them (e.g. it was just verified): it is no longer active anyway.
                db.ChangeTracker.Clear();
            }
        }

        public async Task AddAsync(SendOtp otp, CancellationToken cancellationToken = default)
        {
            db.SendOtps.Add(otp);
            await db.SaveChangesAsync(cancellationToken);
        }

        public async Task<bool> UpdateAsync(SendOtp otp, CancellationToken cancellationToken = default)
        {
            otp.ConcurrencyStamp = Guid.NewGuid();
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (DbUpdateConcurrencyException)
            {
                db.Entry(otp).State = EntityState.Detached;
                return false;
            }
        }
    }
}
