// Core em domain da aplicação MotoristaService, responsável por representar o contexto do tenant 
namespace MotoristaService.Core.Tenancy;

public sealed record TenantContext(
    Guid OrganizationId,
    Guid UserId,
    Guid DeviceId,
    Guid OperationId,
    Guid BranchId,
    string Role,
    string BubbleUserId);
