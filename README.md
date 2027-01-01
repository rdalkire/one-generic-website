# one-generic-website

## Configuration

The application reads standard ASP.NET Core configuration from
`appsettings.json`, environment-specific settings, environment variables and
user secrets.

### SQLite databases

The default development configuration uses two SQLite databases:

```json
{
  "ConnectionStrings": {
    "SomeDbContext": "Data Source=../SqlLiteData/StarterApp.db",
    "SomeIdDbContextConnection": "Data Source=../SqlLiteData/Ids.db"
  }
}
```

`SomeDbContext` stores application content. `SomeIdDbContextConnection`
stores ASP.NET Core Identity account data.

To override either database, set the corresponding connection string in
`appsettings.json`, user secrets or an environment variable:

```text
ConnectionStrings__SomeDbContext=Data Source=/absolute/path/StarterApp.db
ConnectionStrings__SomeIdDbContextConnection=Data Source=/absolute/path/Ids.db
```

Install Entity Framework Core tools and create the database artifacts from the
repository root:

```bash
dotnet tool install --global dotnet-ef
dotnet ef database update --project StarterApp --context SomeDbContext
dotnet ef database update --project StarterApp --context SomeIdDbContext
```

### Public sign-in link

By default, the public UI does not display a Sign in link. The account route
remains available directly at `/account/sign-in`.

To enable the public link, set:

```json
{
  "PublicUi": {
    "ShowSignInLink": true
  }
}
```

The environment-variable form is:

```text
PublicUi__ShowSignInLink=true
```

The default is `false` when the setting is missing. Signed-in users
continue to see their account and sign-out controls.

### Primary owner and content editors

Authorization uses Identity account IDs, not usernames or email addresses.
Configure a required primary owner and optional content editors with:

```text
ContentAuthorization:PrimaryOwnerId
ContentAuthorization:EditorIds
```

The primary owner is also authorized automatically and does not need to be
included in `EditorIds`.

For development, find the account ID in the Identity database:

```bash
sqlite3 SqlLiteData/Ids.db
sqlite> SELECT Id, UserName, Email FROM AspNetUsers;
sqlite> .quit
```

Then store the configuration with user secrets:

```bash
dotnet user-secrets set "ContentAuthorization:PrimaryOwnerId" "<owner-guid>" \
  --project StarterApp

dotnet user-secrets set "ContentAuthorization:EditorIds:0" "<editor-1-guid>" \
  --project StarterApp

dotnet user-secrets set "ContentAuthorization:EditorIds:1" "<editor-2-guid>" \
  --project StarterApp
```

For deployment, supply the values through protected environment variables:

```text
ContentAuthorization__PrimaryOwnerId=<owner-guid>
ContentAuthorization__EditorIds__0=<editor-1-guid>
ContentAuthorization__EditorIds__1=<editor-2-guid>
```

The application fails startup if `PrimaryOwnerId` is missing or contains
surrounding whitespace.
