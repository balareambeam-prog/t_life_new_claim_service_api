using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using t_life_new_claim_service_api.Models.Domain;
using t_life_new_claim_service_api.Models.Notification;
using t_life_new_claim_service_api.Security;
using t_life_new_claim_service_api.Services.Notification;

namespace t_life_new_claim_service_api.Controllers
{
    /// <summary>Push notifications through Firebase Cloud Messaging (FCM).</summary>
    [Authorize(Policy = AuthPolicies.ClaimService)]
    [EnableRateLimiting(RateLimitPolicies.Notification)]
    [ApiController]
    [Route("api/[controller]/[action]")]
    [Produces("application/json")]
    public class NotificationController(INotificationService notificationService) : ControllerBase
    {
        /// <summary>Send a notification to one device (individual).</summary>
        /// <response code="200">Sent; data.message_id is the FCM message id</response>
        /// <response code="400">Invalid request, or the token is invalid/unregistered (code NOTIFY_TOKEN_INVALID: delete the token)</response>
        /// <response code="401">Unauthorized</response>
        /// <response code="429">Too many requests</response>
        /// <response code="502">FCM did not accept the message</response>
        /// <response code="503">FCM is not configured</response>
        [HttpPost]
        [ProducesResponseType<Response<NotificationSendResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Response<NotificationSendResponse>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<Response<NotificationSendResponse>>(StatusCodes.Status502BadGateway)]
        public async Task<ActionResult<Response<NotificationSendResponse>>> SendToDevice(SendToDeviceRequest request, CancellationToken cancellationToken)
            => ToActionResult(await notificationService.SendToDeviceAsync(request, cancellationToken));

        /// <summary>Broadcast the same notification to a list of devices (per person).</summary>
        /// <remarks>
        /// Sent in FCM batches of 500, up to Fcm:MaxBroadcastTokens tokens. A partial failure is still 200 with
        /// code NOTIFY_PARTIAL; <c>failures[].remove_token</c> = true marks tokens the caller should delete.
        /// </remarks>
        /// <response code="200">All sent (00), or some sent (NOTIFY_PARTIAL)</response>
        /// <response code="400">Invalid request</response>
        /// <response code="401">Unauthorized</response>
        /// <response code="429">Too many requests</response>
        /// <response code="502">No token was sent</response>
        /// <response code="503">FCM is not configured</response>
        [HttpPost]
        [ProducesResponseType<Response<BroadcastResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Response<BroadcastResponse>>(StatusCodes.Status502BadGateway)]
        public async Task<ActionResult<Response<BroadcastResponse>>> BroadcastToDevices(BroadcastToDevicesRequest request, CancellationToken cancellationToken)
            => ToActionResult(await notificationService.BroadcastToDevicesAsync(request, cancellationToken));

        /// <summary>Broadcast a notification to a group: every device subscribed to the FCM topic.</summary>
        /// <remarks>Add devices to the group with SubscribeTopic first.</remarks>
        /// <response code="200">Sent</response>
        /// <response code="400">Invalid request</response>
        /// <response code="401">Unauthorized</response>
        /// <response code="429">Too many requests</response>
        /// <response code="502">FCM did not accept the message</response>
        /// <response code="503">FCM is not configured</response>
        [HttpPost]
        [ProducesResponseType<Response<NotificationSendResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Response<NotificationSendResponse>>(StatusCodes.Status502BadGateway)]
        public async Task<ActionResult<Response<NotificationSendResponse>>> SendToTopic(SendToTopicRequest request, CancellationToken cancellationToken)
            => ToActionResult(await notificationService.SendToTopicAsync(request, cancellationToken));

        /// <summary>Add devices to a group (FCM topic).</summary>
        /// <response code="200">All added (00), or some added (NOTIFY_PARTIAL)</response>
        /// <response code="400">Invalid request</response>
        /// <response code="401">Unauthorized</response>
        /// <response code="502">No token was added</response>
        /// <response code="503">FCM is not configured</response>
        [HttpPost]
        [ProducesResponseType<Response<TopicSubscriptionResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Response<TopicSubscriptionResponse>>(StatusCodes.Status502BadGateway)]
        public async Task<ActionResult<Response<TopicSubscriptionResponse>>> SubscribeTopic(TopicSubscriptionRequest request, CancellationToken cancellationToken)
            => ToActionResult(await notificationService.SubscribeToTopicAsync(request, cancellationToken));

        /// <summary>Remove devices from a group (FCM topic).</summary>
        /// <response code="200">All removed (00), or some removed (NOTIFY_PARTIAL)</response>
        /// <response code="400">Invalid request</response>
        /// <response code="401">Unauthorized</response>
        /// <response code="502">No token was removed</response>
        /// <response code="503">FCM is not configured</response>
        [HttpPost]
        [ProducesResponseType<Response<TopicSubscriptionResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<Response<TopicSubscriptionResponse>>(StatusCodes.Status502BadGateway)]
        public async Task<ActionResult<Response<TopicSubscriptionResponse>>> UnsubscribeTopic(TopicSubscriptionRequest request, CancellationToken cancellationToken)
            => ToActionResult(await notificationService.UnsubscribeFromTopicAsync(request, cancellationToken));

        private ObjectResult ToActionResult<T>(Response<T> response)
        {
            if (response.Success == true)
                return Ok(response);

            var status = response.Code switch
            {
                ResponseCodes.InvalidRequest => StatusCodes.Status400BadRequest,
                ResponseCodes.NotificationTokenInvalid => StatusCodes.Status400BadRequest,
                ResponseCodes.NotificationFailed => StatusCodes.Status502BadGateway,
                ResponseCodes.NotificationNotConfigured => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status500InternalServerError,
            };
            return StatusCode(status, response);
        }
    }
}
