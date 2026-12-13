using BOF2.Api.Infrastructure;
using BOF2.Application.Common;
using BOF2.Application.PostPayments;
using BOF2.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BOF2.Api.Controllers;

[ApiController]
[Authorize]
public class PostPaymentsController(IPostPaymentService payments) : ControllerBase
{
    /// <summary>The QR code and fee shown to a company while it pays for an advertisement.</summary>
    [HttpGet("api/payment-info")]
    [Authorize(Roles = Roles.Company + "," + Roles.Admin)]
    public Task<PaymentInfoDto> GetInfo(CancellationToken ct) => payments.GetInfoAsync(ct);

    [HttpPut("api/admin/payment-info")]
    [Authorize(Roles = Roles.Admin)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public Task<PaymentInfoDto> UpdateInfo([FromForm] PaymentInfoRequest request, IFormFile? qr, CancellationToken ct) =>
        qr.WithUploadAsync(upload => payments.UpdateInfoAsync(request, upload, ct));

    [HttpGet("api/admin/post-payments")]
    [Authorize(Roles = Roles.Admin)]
    public Task<PagedResult<AdminPostPaymentDto>> List([FromQuery] PostPaymentQuery query, CancellationToken ct) =>
        payments.ListAsync(query, ct);

    [HttpGet("api/admin/platform-wallet")]
    [Authorize(Roles = Roles.Admin)]
    public Task<PlatformWalletDto> Wallet(CancellationToken ct) => payments.GetWalletAsync(ct);

    [HttpPost("api/admin/post-payments/{postId:guid}/verify")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Verify(Guid postId, CancellationToken ct)
    {
        await payments.VerifyAsync(postId, ct);
        return NoContent();
    }

    [HttpPost("api/admin/post-payments/{postId:guid}/reject")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Reject(Guid postId, RejectPostPaymentRequest request, CancellationToken ct)
    {
        await payments.RejectAsync(postId, request, ct);
        return NoContent();
    }
}
