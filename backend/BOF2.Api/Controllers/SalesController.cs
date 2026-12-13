using BOF2.Application.Wallet;
using BOF2.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BOF2.Api.Controllers;

[ApiController]
[Route("api/sales")]
[Authorize(Roles = Roles.Company)]
public class SalesController(IWalletService wallet) : ControllerBase
{
    /// <summary>The company's product orders and the money from them (delivery charges included).</summary>
    [HttpGet]
    public Task<SalesDto> Get(CancellationToken ct) => wallet.GetSalesAsync(ct);
}
