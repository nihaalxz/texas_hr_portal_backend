using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TexasHrPortal.Infrastructure.Data;

public sealed class HrDbContextFactory : IDesignTimeDbContextFactory<HrDbContext>
{
    public HrDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<HrDbContext>();
        optionsBuilder.UseSqlServer(
            "Server=(localdb)\\mssqllocaldb;Database=TexasHrPortal_DesignTime;Trusted_Connection=True;TrustServerCertificate=True;");

        return new HrDbContext(optionsBuilder.Options);
    }
}
