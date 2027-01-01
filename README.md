# one-generic-website

Mainly for basic blogging.

## To Do
Things I still want to do with this:
  - [ ] 0100 Get/make a way to do security admin
  - [ ] 0200 Via a hyperlink, incorporate a separately-created react app that hooks into the same identity model, somehow
  - [ ] 0300 Port the main blog part to an API/React architecture
  - [ ] 0390 Add a way for user to switch to a dark theme
  - [ ] 0400 Separate the parts into a clean (or "onion") architecture.  Or at least put models and data-access functionality into separate projects.
  - [ ] 0500 Make the deployment generic and more automated, and test the automation using another simple feature update.  Maybe a green page
  - [ ] 0600 Add markdown parsing
  - [ ] 0700 Add image support
  - [ ] 0800 Add blog records to CRUD
  - [ ] 0900 Add a way to make selected entries public
  - [ ] 1000 Add support for multiple DB back-ends:
      - [ ] 1050 SQL Server
      - [ ] 1100 Oracle
      - [ ] 1150 Postgres
      - [ ] 1200 MySQL

## Tooling notes
  - Primarily using Visual Studio Code, with extensions:
    + C# Dev Kit
    + Todo Tree
  - Run the .NET tests with `dotnet test one-generic-website.sln`.
    They use isolated SQLite databases, not the configured application database.
  - The EF mapping for `HomeText.Value` matches the nullable column in the
    migration history; the application still requires a value in submitted input.
  - Use the following to install EF tools (using powershell):  
    `dotnet tool install --global dotnet-ef`
  - Then, to create the sqlLite database artifacts for development/debugging purposes:
    ```
    dotnet ef database update --project StarterApp --context SomeDbContext
    dotnet ef database update --project StarterApp --context SomeIdDbContext
    ```

## Public UI sign-in link

By default, anonymous visitors do not see a Sign in link. This keeps the site
privacy-focused while the account route remains reachable manually:

```text
/account/sign-in
```

To show Sign in publicly, set this in `appsettings.json`, user secrets or an
environment variable:

```json
{
  "PublicUi": {
    "ShowSignInLink": true
  }
}
```

Environment-variable form:

```text
PublicUi__ShowSignInLink=true
```

Signed-in users continue to see Account/Sign out controls regardless of this
setting. The default is `false` if the setting is missing or invalid.

## Browser title and branding

The browser title follows the public site name and current page:

```text
<SiteName> - Home
<SiteName> - Sign in
<SiteName> - Account
<SiteName> - Privacy
<SiteName> - Red Page
```

The React entry has no generic logo or technology-brand favicon. Branding is
reserved for later admin configuration.

The React browser document title is dynamic:

```text
<SiteName> - Home
<SiteName> - Sign in
<SiteName> - Account
<SiteName> - Privacy
<SiteName> - Red Page
```

The React entry currently has no default logo or technology-brand favicon.
Admin-configurable logo and favicon support is future work.

## Public Sign-in Link

The React header hides the Sign in link by default. This is configured with:

```json
{
  "PublicUi": {
    "ShowSignInLink": false
  }
}
```

Set `ShowSignInLink` to `true` to show the anonymous Sign in link. The setting
can also be supplied as:

```text
PublicUi__ShowSignInLink=true
```

Anonymous users can always reach the sign-in route directly at
`/account/sign-in`. Signed-in users see Account and Sign out regardless of the
flag.

## Initialize the application owner and editors

The application uses the Identity account ID, not an email address, as the
authorization identifier. The primary owner and optional editors are read from:

```text
ContentAuthorization:PrimaryOwnerId
ContentAuthorization:EditorIds
```

For development, store these values with .NET user secrets. The project already
has a `UserSecretsId`.

1. Start from a disposable or existing Identity database and find the account:

   ```bash
   sqlite3 StarterApp/../SqlLiteData/Ids.db
   sqlite> SELECT Id, UserName, Email FROM AspNetUsers;
   sqlite> .quit
   ```

   Use the `AspNetUsers.Id` GUID. It is not the username or email address.

2. Configure the primary owner:

   ```bash
   dotnet user-secrets set "ContentAuthorization:PrimaryOwnerId" "<owner-guid>" \
     --project StarterApp
   ```

3. Optionally configure editors. Do not repeat the owner ID; the owner is
   authorized automatically.

   ```bash
   dotnet user-secrets set "ContentAuthorization:EditorIds:0" "<editor-1-guid>" \
     --project StarterApp
   dotnet user-secrets set "ContentAuthorization:EditorIds:1" "<editor-2-guid>" \
     --project StarterApp
   ```

4. Restart the application. If the primary owner is missing or malformed, the
   application fails startup. An account not present in the owner/editor
   allowlist cannot access Home Text management or Identity account management.
   Account changes remain limited to the primary owner.

For production, supply the same keys through the deployment's protected
configuration/environment variables:

```text
ContentAuthorization__PrimaryOwnerId=<owner-guid>
ContentAuthorization__EditorIds__0=<editor-1-guid>
ContentAuthorization__EditorIds__1=<editor-2-guid>
```

### Planned first-run setup utility

Plan item `0730` will add a separate administrator utility to create or locate
the primary Identity account, display its stable ID and update the development
or deployment configuration. Its intended commands are:

```text
StarterApp.Setup owner --email <owner-email>
StarterApp.Setup add-editor --email <editor-email>
StarterApp.Setup remove-editor --email <editor-email>
StarterApp.Setup list
```

These commands are not yet implemented. Until the utility exists, use the
database query and user-secrets/environment steps above. Passwords must remain
interactive and must never be placed in command arguments.
