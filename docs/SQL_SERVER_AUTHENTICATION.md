# SQL Server authentication

Edit `OpsPilot.Api/appsettings.json` directly:

```json
"ConnectionStrings": {
  "OpsPilot": "Server=YOUR_SERVER;Database=OpsPilotDb;User Id=YOUR_SQL_LOGIN;Password=YOUR_SQL_PASSWORD;Encrypt=True;TrustServerCertificate=True"
}
```

Replace the placeholders with your SQL Server, database and SQL login/password. For a named instance in JSON use two backslashes, for example `Server=YOUR_SERVER\\YOUR_INSTANCE`. Do not add Integrated Security/Trusted_Connection when using SQL Server authentication. TrustServerCertificate=True is for local development certificates; use a trusted certificate and False for production. Do not commit real credentials.

Program.cs reads `builder.Configuration.GetConnectionString("OpsPilot")` and passes it to `UseSqlServer` for OpsPilotDbContext. The design-time factory reads the same appsettings file when invoked from either the OpsPilot solution folder or the API project folder.

Apply migrations manually using your preferred EF tooling. No migration or database update was executed for this configuration change. Restart the API after editing. Existing environment/user-secrets overrides, if configured, retain normal ASP.NET precedence; the previously launched API inherited a LocalDB environment connection, so that existing process must be stopped and started anew without that override.

No setup script is required for changing the database connection. The selected SQL-authentication connection cannot be verified until you supply its values. Existing JWT authentication and release HOLD status are unchanged.
