using BankCore.Api.Contracts;
using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Controllers;

[ApiController]
[Route("tenants")]
public class TenantsController : ControllerBase
{
    private readonly BankCoreDbContext _db;
    public TenantsController(BankCoreDbContext db) => _db = db;

    [HttpPost]
    public async Task<TenantResponse> Create([FromBody] TenantCreateRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length < 2)
            throw new ValidationException("Name inválido.");

        var exists = await _db.Tenants.AnyAsync(t => t.Name == req.Name);
        if (exists) throw new ConflictException("Tenant já existe.");

        var t = new Tenant { Name = req.Name };
        _db.Tenants.Add(t);
        await _db.SaveChangesAsync();

        return new TenantResponse(t.Id, t.Name);
    }

    // GET /tenants
    [HttpGet]
    public async Task<IEnumerable<TenantResponse>> GetAll()
    {
        var tenants = await _db.Tenants
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .ToListAsync();

        return tenants.Select(t => new TenantResponse(t.Id, t.Name));
    }

    // GET /tenants/{id}
    [HttpGet("{tenantId:guid}")]
    public async Task<TenantResponse> GetById([FromRoute] Guid tenantId)
    {
        var t = await _db.Tenants
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == tenantId);

        if (t is null) throw new NotFoundException("Tenant não encontrado.");

        return new TenantResponse(t.Id, t.Name);
    }
}
