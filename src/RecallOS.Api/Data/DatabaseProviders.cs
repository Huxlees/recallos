using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace RecallOS.Api.Data;

public sealed class SqliteRecallDb(DbContextOptions<SqliteRecallDb> options, ClinicScope scope) : RecallDb(options, scope);
public sealed class PostgresRecallDb(DbContextOptions<PostgresRecallDb> options, ClinicScope scope) : RecallDb(options, scope);

public sealed class SqliteRecallDbFactory : IDesignTimeDbContextFactory<SqliteRecallDb>
{
    public SqliteRecallDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqliteRecallDb>().UseSqlite("Data Source=recallos-design.db").Options, new ClinicScope());
}

public sealed class PostgresRecallDbFactory : IDesignTimeDbContextFactory<PostgresRecallDb>
{
    public PostgresRecallDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PostgresRecallDb>().UseNpgsql("Host=localhost;Database=recallos_design;Username=recallos").Options,
            new ClinicScope());
}
