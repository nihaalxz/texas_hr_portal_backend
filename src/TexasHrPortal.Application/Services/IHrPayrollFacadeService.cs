using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TexasHrPortal.Contracts.Payroll;

namespace TexasHrPortal.Application.Services;

public interface IHrPayrollFacadeService
{
    Task<HrDashboardResponse> GetDashboardAsync(CancellationToken ct = default);
    Task<List<HrStaffDirectoryItemResponse>> GetStaffDirectoryAsync(
        string? portalType = null,
        string? profileStatus = null,
        string? balanceState = null,
        string? profileState = null,
        string? search = null,
        CancellationToken ct = default);
    Task<HrEmployeeDossierResponse?> GetEmployeeDossierAsync(
        long profileId,
        int? month = null,
        int? year = null,
        string? transactionType = null,
        CancellationToken ct = default);
}
