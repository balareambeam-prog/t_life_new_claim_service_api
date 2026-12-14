using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using t_life_new_claim_service_api.Models.Domain;
using t_life_new_claim_service_api.Models.Sms;
using t_life_new_claim_service_api.Security;
using t_life_new_claim_service_api.Services.Sms;

namespace t_life_new_claim_service_api.Controllers
{
    [Authorize(Policy = AuthPolicies.ClaimService)]
    [EnableRateLimiting(RateLimitPolicies.Sms)]
    [ApiController]
    [Route("api/[controller]/[action]")]
    [Produces("application/json")]
    public class SmsController(IMessageOtpService messageOtpService) : ControllerBase
    {
        /// <summary>Send an SMS. Uses <c>message</c> if given, otherwise the SMSMessage template with $(name).</summary>
        /// <response code="200">Sent</response>
        /// <response code="400">Invalid request</response>
        /// <response code="401">Unauthorized</response>
        /// <response code="429">Too many requests</response>
        /// <response code="502">SMS provider did not accept the message</response>
        [HttpPost]
        [ProducesResponseType<Response<string>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Response<string>>(StatusCodes.Status502BadGateway)]
        public async Task<ActionResult<Response<string>>> SendMessage(SmsMessageRequest request, CancellationToken cancellationToken)
            => ToActionResult(await messageOtpService.SendMessageAsync(request, cancellationToken));

        /// <summary>Generate an OTP and send it by SMS.</summary>
        /// <remarks>Optional <c>message</c> must contain $(otp); $(ref) and $(exp) are optional.</remarks>
        /// <response code="200">OTP sent; use message_id and ref to verify</response>
        /// <response code="400">Invalid request</response>
        /// <response code="401">Unauthorized</response>
        /// <response code="429">Number locked after too many wrong attempts (data.expires_date = lock end), or rate limit</response>
        /// <response code="502">SMS provider did not accept the message</response>
        [HttpPost]
        [ProducesResponseType<Response<MessageOtpResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Response<MessageOtpResponse>>(StatusCodes.Status429TooManyRequests)]
        [ProducesResponseType<Response<MessageOtpResponse>>(StatusCodes.Status502BadGateway)]
        public async Task<ActionResult<Response<MessageOtpResponse>>> SendMessageOtp(MessageRequest request, CancellationToken cancellationToken)
            => ToActionResult(await messageOtpService.SendMessageOtpAsync(request, cancellationToken));

        /// <summary>Verify an OTP.</summary>
        /// <remarks>
        /// Always 200: check <c>success</c> and <c>code</c> (OTP_INVALID, OTP_EXPIRED, OTP_LIMIT).
        /// <c>checksum</c> = HMAC-SHA256(MessageOtpKey, message_id + ref + otp + success) in lowercase hex.
        /// </remarks>
        /// <response code="200">Result of the verification</response>
        /// <response code="400">Invalid request</response>
        /// <response code="401">Unauthorized</response>
        [HttpPost]
        [ProducesResponseType<Response<string>>(StatusCodes.Status200OK)]
        public async Task<ActionResult<Response<string>>> VerifyMessageOtp(MessageOtpRequest request, CancellationToken cancellationToken)
            => Ok(await messageOtpService.VerifyOtpAsync(request, cancellationToken));

        private ObjectResult ToActionResult<T>(Response<T> response)
        {
            if (response.Success == true)
                return Ok(response);

            var status = response.Code switch
            {
                ResponseCodes.InvalidRequest => StatusCodes.Status400BadRequest,
                ResponseCodes.OtpLimit => StatusCodes.Status429TooManyRequests,
                ResponseCodes.SmsFailed => StatusCodes.Status502BadGateway,
                _ => StatusCodes.Status500InternalServerError,
            };
            return StatusCode(status, response);
        }
    }
}
