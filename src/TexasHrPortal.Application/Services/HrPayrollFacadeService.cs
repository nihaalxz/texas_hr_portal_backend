using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TexasHrPortal.Application.Interfaces;
using TexasHrPortal.Contracts.Payroll;

namespace TexasHrPortal.Application.Services;

public sealed class HrPayrollFacadeService : IHrPayrollFacadeService
{
    private readonly IAccountsPortalClient _accountsClient;

    public HrPayrollFacadeService(IAccountsPortalClient accountsClient)
    {
        _accountsClient = accountsClient;
    }

    public async Task<HrDashboardResponse> GetDashboardAsync(CancellationToken ct = default)
    {
        var directoryTask = _accountsClient.GetStaffDirectoryAsync(ct);
        var profilesTask = _accountsClient.GetSalaryProfilesAsync(null, null, ct);
        var walletsTask = _accountsClient.GetStaffWalletsAsync(null, "Active", ct);
        var paymentsTask = _accountsClient.GetSalaryPaymentsAsync(null, null, null, null, ct);

        await Task.WhenAll(directoryTask, profilesTask, walletsTask, paymentsTask);

        var directory = await directoryTask;
        var profiles = await profilesTask;
        var wallets = await walletsTask;
        var payments = await paymentsTask;

        var activeProfiles = profiles.Where(p => string.Equals(p.Status, "Active", StringComparison.OrdinalIgnoreCase)).ToList();
        var monthlyCommitment = activeProfiles.Sum(p => p.BasicSalary + p.DefaultMonthlyIncentive);

        var profileKeys = profiles
            .Select(p => ($"{p.PortalType.Trim().ToLowerInvariant()}_{p.PortalUserId}"))
            .ToHashSet();

        var unconfiguredCount = directory.Count(u =>
            !profileKeys.Contains($"{u.PortalType.Trim().ToLowerInvariant()}_{u.PortalUserId}"));

        var portalOrder = new[] { "Account", "Sales", "Operational", "Other" };
        var allPortalTypes = portalOrder
            .Concat(directory.Select(d => d.PortalType))
            .Concat(profiles.Select(p => p.PortalType))
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var breakdown = new List<HrPortalBreakdownItemResponse>();
        foreach (var portal in allPortalTypes)
        {
            var portalUsersCount = directory.Count(u => string.Equals(u.PortalType, portal, StringComparison.OrdinalIgnoreCase));
            var portalProfiles = profiles.Where(p => string.Equals(p.PortalType, portal, StringComparison.OrdinalIgnoreCase)).ToList();
            var portalActive = portalProfiles.Where(p => string.Equals(p.Status, "Active", StringComparison.OrdinalIgnoreCase)).ToList();

            var owed = portalActive.Where(p => p.Wallet < 0).Sum(p => Math.Abs(p.Wallet));
            var advances = portalActive.Where(p => p.Wallet > 0).Sum(p => p.Wallet);
            var commitment = portalActive.Sum(p => p.BasicSalary + p.DefaultMonthlyIncentive);

            if (portalUsersCount > 0 || portalProfiles.Count > 0)
            {
                breakdown.Add(new HrPortalBreakdownItemResponse(
                    PortalType: portal,
                    StaffCount: Math.Max(portalUsersCount, portalProfiles.Count),
                    ProfiledCount: portalProfiles.Count,
                    ActiveProfileCount: portalActive.Count,
                    MonthlyCommitment: commitment,
                    OwedToStaff: owed,
                    AdvancesHeld: advances
                ));
            }
        }

        var recentPayments = payments
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Id)
            .Take(8)
            .ToList();

        return new HrDashboardResponse(
            TotalDirectoryStaff: directory.Count,
            ActiveSalaryProfiles: activeProfiles.Count,
            UnconfiguredStaffCount: unconfiguredCount,
            MonthlyPayrollCommitment: monthlyCommitment,
            TotalOwedToStaff: wallets.TotalOwedToStaff,
            TotalAdvancesPaid: wallets.TotalAdvancesPaid,
            NetWalletBalance: wallets.NetWalletBalance,
            OwedStaffCount: wallets.OwedStaffCount,
            AdvanceStaffCount: wallets.AdvanceStaffCount,
            SettledStaffCount: wallets.SettledStaffCount,
            PortalBreakdown: breakdown,
            RecentPayments: recentPayments
        );
    }

    public async Task<List<HrStaffDirectoryItemResponse>> GetStaffDirectoryAsync(
        string? portalType = null,
        string? profileStatus = null,
        string? balanceState = null,
        string? profileState = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var directoryTask = _accountsClient.GetStaffDirectoryAsync(ct);
        var profilesTask = _accountsClient.GetSalaryProfilesAsync(null, null, ct);
        var walletsTask = _accountsClient.GetStaffWalletsAsync(null, null, ct);

        await Task.WhenAll(directoryTask, profilesTask, walletsTask);

        var directory = await directoryTask;
        var profiles = await profilesTask;
        var wallets = (await walletsTask).Wallets ?? new List<StaffWalletSummaryResponse>();

        var walletStatusByProfileId = wallets.ToDictionary(w => w.SalaryProfileId, w => w.WalletStatus);
        var profileByKey = profiles
            .GroupBy(p => $"{p.PortalType.Trim().ToLowerInvariant()}_{p.PortalUserId}")
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => string.Equals(x.Status, "Active", StringComparison.OrdinalIgnoreCase)).ThenByDescending(x => x.Id).First());

        var rows = new List<HrStaffDirectoryItemResponse>();
        var seenKeys = new HashSet<string>();

        foreach (var staff in directory)
        {
            var key = $"{staff.PortalType.Trim().ToLowerInvariant()}_{staff.PortalUserId}";
            seenKeys.Add(key);
            profileByKey.TryGetValue(key, out var profile);

            rows.Add(BuildDirectoryItem(
                portalType: profile?.PortalType ?? staff.PortalType,
                portalUserId: staff.PortalUserId,
                name: !string.IsNullOrWhiteSpace(profile?.EmployeeName) ? profile.EmployeeName : staff.Name,
                email: !string.IsNullOrWhiteSpace(profile?.EmployeeEmail) ? profile.EmployeeEmail : staff.Email,
                portalRole: staff.Role,
                profile: profile,
                walletStatusByProfileId: walletStatusByProfileId));
        }

        // Include any standalone/manual salary profiles ("Other" or deactivated portal users)
        foreach (var kvp in profileByKey)
        {
            if (seenKeys.Contains(kvp.Key)) continue;
            var profile = kvp.Value;
            rows.Add(BuildDirectoryItem(
                portalType: profile.PortalType,
                portalUserId: profile.PortalUserId,
                name: profile.EmployeeName,
                email: profile.EmployeeEmail,
                portalRole: profile.Designation,
                profile: profile,
                walletStatusByProfileId: walletStatusByProfileId));
        }

        IEnumerable<HrStaffDirectoryItemResponse> filtered = rows;

        if (!string.IsNullOrWhiteSpace(portalType) && !portalType.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(x => string.Equals(x.PortalType, portalType.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(profileState) && !profileState.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (profileState.Equals("configured", StringComparison.OrdinalIgnoreCase))
                filtered = filtered.Where(x => x.HasSalaryProfile);
            else if (profileState.Equals("unconfigured", StringComparison.OrdinalIgnoreCase))
                filtered = filtered.Where(x => !x.HasSalaryProfile);
        }

        if (!string.IsNullOrWhiteSpace(profileStatus) && !profileStatus.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(x => string.Equals(x.ProfileStatus, profileStatus.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(balanceState) && !balanceState.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(x => string.Equals(x.WalletStatus, balanceState.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(x =>
                x.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(x.EmployeeCode) && x.EmployeeCode.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(x.Designation) && x.Designation.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        return filtered
            .OrderByDescending(x => x.HasSalaryProfile)
            .ThenByDescending(x => string.Equals(x.ProfileStatus, "Active", StringComparison.OrdinalIgnoreCase))
            .ThenBy(x => x.Name)
            .ToList();
    }

    public async Task<HrEmployeeDossierResponse?> GetEmployeeDossierAsync(
        long profileId,
        int? month = null,
        int? year = null,
        string? transactionType = null,
        CancellationToken ct = default)
    {
        var profile = await _accountsClient.GetSalaryProfileByIdAsync(profileId, ct);
        if (profile == null) return null;

        var statementTask = _accountsClient.GetStaffWalletStatementAsync(profileId, month, year, transactionType, ct);
        var revisionsTask = _accountsClient.GetSalaryRevisionsAsync(profileId, ct);
        var paymentsTask = _accountsClient.GetSalaryPaymentsAsync(null, null, null, profile.PortalType, ct);

        await Task.WhenAll(statementTask, revisionsTask, paymentsTask);

        var statement = await statementTask ?? new StaffWalletStatementResponse(
            new StaffWalletSummaryResponse(
                profile.Id, profile.PortalType, profile.PortalUserId, profile.EmployeeName,
                profile.EmployeeEmail, profile.EmployeeCode, profile.BasicSalary, profile.DefaultMonthlyIncentive,
                profile.Currency, profile.Wallet, DeriveWalletStatus(profile.Wallet), profile.EffectiveFrom,
                profile.Status, null, null, null, profile.Designation),
            new List<StaffWalletTransactionResponse>());

        var revisions = (await revisionsTask)
            .OrderByDescending(r => r.EffectiveDate)
            .ThenByDescending(r => r.Id)
            .ToList();

        var payments = (await paymentsTask)
            .Where(p => p.SalaryProfileId == profileId)
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Id)
            .ToList();

        return new HrEmployeeDossierResponse(profile, statement, revisions, payments);
    }

    private static HrStaffDirectoryItemResponse BuildDirectoryItem(
        string portalType,
        long portalUserId,
        string name,
        string email,
        string? portalRole,
        SalaryProfileResponse? profile,
        Dictionary<long, string> walletStatusByProfileId)
    {
        if (profile == null)
        {
            return new HrStaffDirectoryItemResponse(
                PortalType: portalType,
                PortalUserId: portalUserId,
                Name: name,
                Email: email,
                PortalRole: portalRole,
                HasSalaryProfile: false,
                SalaryProfileId: null,
                EmployeeCode: null,
                Designation: null,
                BasicSalary: 0m,
                DefaultMonthlyIncentive: 0m,
                MonthlyPackage: 0m,
                Currency: "BHD",
                Wallet: 0m,
                WalletStatus: null,
                ProfileStatus: null,
                EffectiveFrom: null);
        }

        var wStatus = walletStatusByProfileId.TryGetValue(profile.Id, out var mappedStatus)
            ? mappedStatus
            : DeriveWalletStatus(profile.Wallet);

        return new HrStaffDirectoryItemResponse(
            PortalType: profile.PortalType,
            PortalUserId: profile.PortalUserId,
            Name: name,
            Email: email,
            PortalRole: portalRole,
            HasSalaryProfile: true,
            SalaryProfileId: profile.Id,
            EmployeeCode: profile.EmployeeCode,
            Designation: profile.Designation,
            BasicSalary: profile.BasicSalary,
            DefaultMonthlyIncentive: profile.DefaultMonthlyIncentive,
            MonthlyPackage: profile.BasicSalary + profile.DefaultMonthlyIncentive,
            Currency: profile.Currency,
            Wallet: profile.Wallet,
            WalletStatus: wStatus,
            ProfileStatus: profile.Status,
            EffectiveFrom: profile.EffectiveFrom);
    }

    private static string DeriveWalletStatus(decimal wallet)
    {
        if (wallet < 0) return "Owed";
        if (wallet > 0) return "Advance";
        return "Settled";
    }
}
