using BankCore.Api.Db;
using BankCore.Api.Domain.Enums;
using BankCore.Api.Domain.Errors;
using BankCore.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Controllers;

[ApiController]
[Route("holds")]
public class HoldsController : ControllerBase
{
    private readonly BankCoreDbContext _db;

    public HoldsController(BankCoreDbContext db)
    {
        _db = db;
    }

    // GET /holds?status=Active
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] HoldStatus? status = null)
    {
        var tenantId = HttpContext.RequireTenantId();

        var q = _db.Holds
            .AsNoTracking()
            .Where(h => h.TenantId == tenantId);

        if (status.HasValue)
            q = q.Where(h => h.Status == status.Value);

        var items = await q
            .OrderBy(h => h.CreatedAt)
            .Select(h => new
            {
                h.Id,
                h.AccountId,
                h.Amount,
                h.Currency,
                h.Status,
                h.Reference,
                h.CreatedAt,
                h.ExpiresAt
            })
            .ToListAsync();

        return Ok(items);
    }
}
