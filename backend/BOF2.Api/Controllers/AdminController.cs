using BOF2.Api.Infrastructure;
using BOF2.Application.Admin;
using BOF2.Application.Ads;
using BOF2.Application.Common;
using BOF2.Application.Vacancies;
using BOF2.Application.Wallet;
using BOF2.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BOF2.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Admin)]
public class AdminController(IAdminService admin, IAdService ads, IWalletService wallet, IVacancyService vacancies) : ControllerBase
{
    [HttpGet("stats")]
    public Task<AdminStatsDto> GetStats(CancellationToken ct) => admin.GetStatsAsync(ct);

    [HttpGet("users")]
    public Task<PagedResult<AdminUserDto>> GetUsers([FromQuery] AdminUserQuery query, CancellationToken ct) =>
        admin.GetUsersAsync(query, ct);

    public record SetUserStatusRequest(bool Disabled);

    [HttpPut("users/{id:guid}/status")]
    public async Task<IActionResult> SetUserStatus(Guid id, SetUserStatusRequest request, CancellationToken ct)
    {
        await admin.SetDisabledAsync(id, request.Disabled, ct);
        return NoContent();
    }

    [HttpGet("ads")]
    public Task<IReadOnlyList<AdDto>> GetAds(CancellationToken ct) => ads.ListAllAsync(ct);

    [HttpPost("ads")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public Task<AdDto> CreateAd([FromForm] AdFormRequest request, IFormFile? image, CancellationToken ct) =>
        image.WithUploadAsync(upload => ads.CreateAsync(request, upload, ct));

    [HttpPut("ads/{id:guid}")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public Task<AdDto> UpdateAd(Guid id, [FromForm] AdFormRequest request, IFormFile? image, CancellationToken ct) =>
        image.WithUploadAsync(upload => ads.UpdateAsync(id, request, upload, ct));

    [HttpGet("withdrawals")]
    public Task<PagedResult<WithdrawalDto>> GetWithdrawals([FromQuery] WithdrawalQuery query, CancellationToken ct) =>
        wallet.ListWithdrawalsAsync(query, ct);

    [HttpPut("withdrawals/{id:guid}")]
    public Task<WithdrawalDto> ProcessWithdrawal(Guid id, ProcessWithdrawalRequest request, CancellationToken ct) =>
        wallet.ProcessWithdrawalAsync(id, request, ct);

    [HttpGet("orders")]
    public Task<IReadOnlyList<PurchaseDto>> GetOrders(CancellationToken ct) => wallet.ListPurchasesAsync(ct);

    [HttpPost("orders/{id:guid}/settle")]
    public async Task<IActionResult> SettleOrder(Guid id, CancellationToken ct)
    {
        await wallet.SettlePurchaseAsync(id, ct);
        return NoContent();
    }

    [HttpGet("vacancies")]
    public Task<IReadOnlyList<VacancyDto>> GetVacancies(CancellationToken ct) => vacancies.ListAllAsync(ct);

    [HttpPost("vacancies")]
    public Task<VacancyDto> CreateVacancy(VacancyRequest request, CancellationToken ct) => vacancies.CreateAsync(request, ct);

    [HttpPut("vacancies/{id:guid}")]
    public Task<VacancyDto> UpdateVacancy(Guid id, VacancyRequest request, CancellationToken ct) =>
        vacancies.UpdateAsync(id, request, ct);

    [HttpGet("vacancy-applications")]
    public Task<PagedResult<VacancyApplicationDto>> GetVacancyApplications([FromQuery] VacancyApplicationQuery query, CancellationToken ct) =>
        vacancies.ListApplicationsAsync(query, ct);

    [HttpPut("vacancy-applications/{id:guid}/status")]
    public Task<VacancyApplicationDto> SetVacancyApplicationStatus(Guid id, SetVacancyApplicationStatusRequest request, CancellationToken ct) =>
        vacancies.SetApplicationStatusAsync(id, request.Status, ct);

    [HttpDelete("vacancies/{id:guid}")]
    public async Task<IActionResult> DeleteVacancy(Guid id, CancellationToken ct)
    {
        await vacancies.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpDelete("ads/{id:guid}")]
    public async Task<IActionResult> DeleteAd(Guid id, CancellationToken ct)
    {
        await ads.DeleteAsync(id, ct);
        return NoContent();
    }
}
