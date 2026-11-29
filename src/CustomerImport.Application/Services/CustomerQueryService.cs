using CustomerImport.Application.Abstractions.Persistence;
using CustomerImport.Application.Common;
using CustomerImport.Application.Common.Exceptions;
using CustomerImport.Application.Dtos;

namespace CustomerImport.Application.Services;

public interface ICustomerQueryService
{
    Task<PagedResult<CustomerDto>> ListAsync(CustomerQuery query, CancellationToken cancellationToken);
    Task<CustomerDto> GetByCustomerNumberAsync(string customerNumber, CancellationToken cancellationToken);
}

public sealed class CustomerQueryService(ICustomerRepository customers) : ICustomerQueryService
{
    public async Task<PagedResult<CustomerDto>> ListAsync(CustomerQuery query, CancellationToken cancellationToken)
    {
        var page = await customers.ListAsync(query, cancellationToken);
        return new PagedResult<CustomerDto>(page.Items.Select(CustomerDto.From).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<CustomerDto> GetByCustomerNumberAsync(string customerNumber, CancellationToken cancellationToken)
    {
        var customer = await customers.GetByCustomerNumberAsync(customerNumber.Trim(), cancellationToken)
                       ?? throw new NotFoundException($"'{customerNumber}' numaralı müşteri bulunamadı.");
        return CustomerDto.From(customer);
    }
}
