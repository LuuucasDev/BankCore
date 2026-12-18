using BankCore.Api.Contracts;
using BankCore.Api.Db;
using BankCore.Api.Domain.Entities;
using BankCore.Api.Domain.Errors;
using BankCore.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BankCore.Api.Controllers;

[ApiController]
[Route("customers")]
public class CustomersController : ControllerBase
{
    private readonly BankCoreDbContext _db;
    public CustomersController(BankCoreDbContext db) => _db = db;

    [HttpPost]
    public async Task<CustomerResponse> Create([FromBody] CustomerCreateRequest req)
    {
        var tenantId = HttpContext.RequireTenantId();

        if (string.IsNullOrWhiteSpace(req.ExternalId))
            throw new ValidationException("ExternalId é obrigatório.");
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Name é obrigatório.");

        var exists = await _db.Customers.AnyAsync(c => c.TenantId == tenantId && c.ExternalId == req.ExternalId);
        if (exists) throw new ConflictException("Customer já existe (ExternalId duplicado).");

        var c = new Customer
        {
            TenantId = tenantId,
            ExternalId = req.ExternalId,
            Name = req.Name,
            Document = req.Document
        };

        _db.Customers.Add(c);
        await _db.SaveChangesAsync();

        return new CustomerResponse(c.Id, c.ExternalId, c.Name, c.Document, c.KycLevel);
    }

    // GET /customers
    [HttpGet]
    public async Task<IEnumerable<CustomerResponse>> GetAll()
    {
        var tenantId = HttpContext.RequireTenantId();

        var customers = await _db.Customers
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId)
            .OrderByDescending(c => c.CreatedAt)
            .Take(200)
            .ToListAsync();

        return customers.Select(c =>
            new CustomerResponse(c.Id, c.ExternalId, c.Name, c.Document, c.KycLevel)
        );
    }

    // GET /customers/{id}
    [HttpGet("{customerId:guid}")]
    public async Task<CustomerResponse> GetById([FromRoute] Guid customerId)
    {
        var tenantId = HttpContext.RequireTenantId();

        var c = await _db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == customerId);

        if (c is null) throw new NotFoundException("Customer não encontrado.");

        return new CustomerResponse(c.Id, c.ExternalId, c.Name, c.Document, c.KycLevel);
    }
}
