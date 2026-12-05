using Microsoft.EntityFrameworkCore;

using WebApi.Data;

using Xunit;

namespace WebApi.Tests
{
    public class MigrationTests
    {
        [Fact]
        public void AdatmodellEsMigraciok_NincsFuggobenLevoValtozas()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql("Host=localhost;Port=5432;Database=Dummy;Username=admin;Password=dummy")
                .Options;

            using var context = new AppDbContext(options);

            Assert.False(context.Database.HasPendingModelChanges());
        }
    }
}