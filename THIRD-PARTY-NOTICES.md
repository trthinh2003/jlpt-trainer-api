# JLPT Trainer API · Third-party notices

## Excel and PDF exports

[Dependency injection](src/JlptTrainer.Infrastructure/DependencyInjection.cs) selects EPPlus NonCommercial and QuestPDF Community. Check eligibility for the organization and use case before deploying or redistributing the API.

- **EPPlus Software AB** supplies EPPlus 7.5.2, EPPlus.Interfaces and EPPlus.System.Drawing. This configuration uses the [PolyForm Noncommercial License 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0/). Commercial use requires an appropriate [commercial license](https://epplussoftware.com/en/LicenseOverview). Include the license text or URL and any required notices when distributing the software.
- **QuestPDF** 2024.10.3 ships a license selection guide in [PackageLicense.md](https://www.nuget.org/packages/QuestPDF/2024.10.3/License). Use the terms for the installed version and check [eligibility](https://www.questpdf.com/license/) before upgrading.
- **Lato** © 2010–2014 by tyPoland Łukasz Dziedzic, reserved font name “Lato”. QuestPDF includes Lato under the [SIL Open Font License 1.1](https://openfontlicense.org/open-font-license-official-text/). Keep the supplied OFL.txt with redistributed font files.

## Dictionary lookup and media

The [lookup client](src/JlptTrainer.Infrastructure/ExternalServices/Jisho/JishoWordLookupService.cs) retrieves Japanese entries through [Jisho.org](https://jisho.org/) and maps spellings, readings and meanings to API results. JMdict data is provided by the [Electronic Dictionary Research and Development Group](https://www.edrdg.org/wiki/index.php/JMdict-EDICT_Dictionary_Project) under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). Credit the source when displaying these results and follow the [EDRDG licence and attribution instructions](https://www.edrdg.org/edrdg/licence.html) when reusing entries.

Only publish images, videos, recordings, lyrics and worksheets you have rights to share. Record the creator, source, permissions and changes for each item. Follow any attribution and redistribution terms attached to that item.

## NuGet inventory

Snapshot of the API project’s .NET 10 restore, including transitive and build dependencies. Each link identifies the exact package version and its license metadata. Retain the applicable license texts, copyright notices, third-party notices and Apache NOTICE files with redistributed binaries. Check native assets separately for each publish target.

| Package | Authors in package metadata | License |
| --- | --- | --- |
| [AWSSDK.Core/4.1.1.1](https://www.nuget.org/packages/AWSSDK.Core/4.1.1.1) | Amazon Web Services | Apache-2.0 |
| [AWSSDK.Extensions.Numerics/4.1.0](https://www.nuget.org/packages/AWSSDK.Extensions.Numerics/4.1.0) | Amazon Web Services | Apache-2.0 |
| [AWSSDK.S3/4.1.2](https://www.nuget.org/packages/AWSSDK.S3/4.1.2) | Amazon Web Services | Apache-2.0 |
| [BCrypt.Net-Next/4.0.3](https://www.nuget.org/packages/BCrypt.Net-Next/4.0.3) | Chris McKee, Ryan D. Emerle, Damien Miller | [MIT](https://github.com/BcryptNet/bcrypt.net/blob/main/licence.txt) |
| [Dapper/2.1.35](https://www.nuget.org/packages/Dapper/2.1.35) | Sam Saffron,Marc Gravell,Nick Craver | Apache-2.0 |
| [EFCore.NamingConventions/10.0.1](https://www.nuget.org/packages/EFCore.NamingConventions/10.0.1) | Shay Rojansky | Apache-2.0 |
| [EPPlus/7.5.2](https://www.nuget.org/packages/EPPlus/7.5.2) | EPPlus Software AB | PolyForm Noncommercial 1.0.0 or commercial |
| [EPPlus.Interfaces/7.5.0](https://www.nuget.org/packages/EPPlus.Interfaces/7.5.0) | EPPlus.Interfaces | PolyForm Noncommercial 1.0.0 or commercial |
| [EPPlus.System.Drawing/7.5.0](https://www.nuget.org/packages/EPPlus.System.Drawing/7.5.0) | EPPlus.System.Drawing | PolyForm Noncommercial 1.0.0 or commercial |
| [FluentValidation/11.10.0](https://www.nuget.org/packages/FluentValidation/11.10.0) | Jeremy Skinner | Apache-2.0 |
| [FluentValidation.DependencyInjectionExtensions/11.10.0](https://www.nuget.org/packages/FluentValidation.DependencyInjectionExtensions/11.10.0) | Jeremy Skinner | Apache-2.0 |
| [Humanizer.Core/2.14.1](https://www.nuget.org/packages/Humanizer.Core/2.14.1) | Mehdi Khalili, Claire Novotny | MIT |
| [MediatR/12.4.1](https://www.nuget.org/packages/MediatR/12.4.1) | Jimmy Bogard | Apache-2.0 |
| [MediatR.Contracts/2.0.1](https://www.nuget.org/packages/MediatR.Contracts/2.0.1) | Jimmy Bogard | Apache-2.0 |
| [Microsoft.AspNetCore.Authentication.JwtBearer/10.0.15](https://www.nuget.org/packages/Microsoft.AspNetCore.Authentication.JwtBearer/10.0.15) | Microsoft | MIT |
| [Microsoft.Bcl.Cryptography/10.0.16](https://www.nuget.org/packages/Microsoft.Bcl.Cryptography/10.0.16) | Microsoft | MIT |
| [Microsoft.Build.Framework/18.0.2](https://www.nuget.org/packages/Microsoft.Build.Framework/18.0.2) | Microsoft | MIT |
| [Microsoft.CodeAnalysis.Analyzers/3.11.0](https://www.nuget.org/packages/Microsoft.CodeAnalysis.Analyzers/3.11.0) | Microsoft | MIT |
| [Microsoft.CodeAnalysis.Common/5.0.0](https://www.nuget.org/packages/Microsoft.CodeAnalysis.Common/5.0.0) | Microsoft | MIT |
| [Microsoft.CodeAnalysis.CSharp/5.0.0](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp/5.0.0) | Microsoft | MIT |
| [Microsoft.CodeAnalysis.CSharp.Workspaces/5.0.0](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp.Workspaces/5.0.0) | Microsoft | MIT |
| [Microsoft.CodeAnalysis.Workspaces.Common/5.0.0](https://www.nuget.org/packages/Microsoft.CodeAnalysis.Workspaces.Common/5.0.0) | Microsoft | MIT |
| [Microsoft.CodeAnalysis.Workspaces.MSBuild/5.0.0](https://www.nuget.org/packages/Microsoft.CodeAnalysis.Workspaces.MSBuild/5.0.0) | Microsoft | MIT |
| [Microsoft.EntityFrameworkCore/10.0.15](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore/10.0.15) | Microsoft | MIT |
| [Microsoft.EntityFrameworkCore.Abstractions/10.0.15](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Abstractions/10.0.15) | Microsoft | MIT |
| [Microsoft.EntityFrameworkCore.Analyzers/10.0.15](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Analyzers/10.0.15) | Microsoft | MIT |
| [Microsoft.EntityFrameworkCore.Design/10.0.15](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Design/10.0.15) | Microsoft | MIT |
| [Microsoft.EntityFrameworkCore.Relational/10.0.15](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Relational/10.0.15) | Microsoft | MIT |
| [Microsoft.Extensions.ApiDescription.Server/6.0.5](https://www.nuget.org/packages/Microsoft.Extensions.ApiDescription.Server/6.0.5) | Microsoft | MIT |
| [Microsoft.Extensions.DependencyModel/10.0.15](https://www.nuget.org/packages/Microsoft.Extensions.DependencyModel/10.0.15) | Microsoft | MIT |
| [Microsoft.IdentityModel.Abstractions/8.23.0](https://www.nuget.org/packages/Microsoft.IdentityModel.Abstractions/8.23.0) | Microsoft | MIT |
| [Microsoft.IdentityModel.JsonWebTokens/8.23.0](https://www.nuget.org/packages/Microsoft.IdentityModel.JsonWebTokens/8.23.0) | Microsoft | MIT |
| [Microsoft.IdentityModel.Logging/8.23.0](https://www.nuget.org/packages/Microsoft.IdentityModel.Logging/8.23.0) | Microsoft | MIT |
| [Microsoft.IdentityModel.Protocols/8.19.2](https://www.nuget.org/packages/Microsoft.IdentityModel.Protocols/8.19.2) | Microsoft | MIT |
| [Microsoft.IdentityModel.Protocols.OpenIdConnect/8.19.2](https://www.nuget.org/packages/Microsoft.IdentityModel.Protocols.OpenIdConnect/8.19.2) | Microsoft | MIT |
| [Microsoft.IdentityModel.Tokens/8.23.0](https://www.nuget.org/packages/Microsoft.IdentityModel.Tokens/8.23.0) | Microsoft | MIT |
| [Microsoft.IO.RecyclableMemoryStream/3.0.1](https://www.nuget.org/packages/Microsoft.IO.RecyclableMemoryStream/3.0.1) | Microsoft | MIT |
| [Microsoft.OpenApi/1.6.14](https://www.nuget.org/packages/Microsoft.OpenApi/1.6.14) | Microsoft | MIT |
| [Microsoft.VisualStudio.SolutionPersistence/1.0.52](https://www.nuget.org/packages/Microsoft.VisualStudio.SolutionPersistence/1.0.52) | Microsoft | MIT |
| [Microsoft.Win32.SystemEvents/8.0.0](https://www.nuget.org/packages/Microsoft.Win32.SystemEvents/8.0.0) | Microsoft | MIT |
| [Mono.TextTemplating/3.0.0](https://www.nuget.org/packages/Mono.TextTemplating/3.0.0) | Mikayla Hutchinson | MIT |
| [Newtonsoft.Json/13.0.4](https://www.nuget.org/packages/Newtonsoft.Json/13.0.4) | James Newton-King | MIT |
| [Npgsql/10.0.3](https://www.nuget.org/packages/Npgsql/10.0.3) | Shay Rojansky,Nikita Kazmin,Brar Piening,Nino Floris,Yoh Deadfall,Austin Drenski,Emil Lenngren,Francisco Figueiredo Jr.,Kenji Uno | PostgreSQL |
| [Npgsql.EntityFrameworkCore.PostgreSQL/10.0.3](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/10.0.3) | Shay Rojansky,Austin Drenski,Yoh Deadfall | PostgreSQL |
| [QuestPDF/2024.10.3](https://www.nuget.org/packages/QuestPDF/2024.10.3) | MarcinZiabek | Community, Professional or Enterprise |
| [SkiaSharp/4.157.0](https://www.nuget.org/packages/SkiaSharp/4.157.0) | Microsoft | MIT |
| [SkiaSharp.NativeAssets.Linux.NoDependencies/4.157.0](https://www.nuget.org/packages/SkiaSharp.NativeAssets.Linux.NoDependencies/4.157.0) | Microsoft | MIT |
| [SkiaSharp.NativeAssets.macOS/4.157.0](https://www.nuget.org/packages/SkiaSharp.NativeAssets.macOS/4.157.0) | Microsoft | MIT |
| [SkiaSharp.NativeAssets.Win32/4.157.0](https://www.nuget.org/packages/SkiaSharp.NativeAssets.Win32/4.157.0) | Microsoft | MIT |
| [Swashbuckle.AspNetCore/6.9.0](https://www.nuget.org/packages/Swashbuckle.AspNetCore/6.9.0) | domaindrivendev | MIT |
| [Swashbuckle.AspNetCore.Swagger/6.9.0](https://www.nuget.org/packages/Swashbuckle.AspNetCore.Swagger/6.9.0) | domaindrivendev | MIT |
| [Swashbuckle.AspNetCore.SwaggerGen/6.9.0](https://www.nuget.org/packages/Swashbuckle.AspNetCore.SwaggerGen/6.9.0) | domaindrivendev | MIT |
| [Swashbuckle.AspNetCore.SwaggerUI/6.9.0](https://www.nuget.org/packages/Swashbuckle.AspNetCore.SwaggerUI/6.9.0) | domaindrivendev | MIT |
| [System.CodeDom/6.0.0](https://www.nuget.org/packages/System.CodeDom/6.0.0) | Microsoft | MIT |
| [System.ComponentModel.Annotations/5.0.0](https://www.nuget.org/packages/System.ComponentModel.Annotations/5.0.0) | Microsoft | MIT |
| [System.Composition/9.0.0](https://www.nuget.org/packages/System.Composition/9.0.0) | Microsoft | MIT |
| [System.Composition.AttributedModel/9.0.0](https://www.nuget.org/packages/System.Composition.AttributedModel/9.0.0) | Microsoft | MIT |
| [System.Composition.Convention/9.0.0](https://www.nuget.org/packages/System.Composition.Convention/9.0.0) | Microsoft | MIT |
| [System.Composition.Hosting/9.0.0](https://www.nuget.org/packages/System.Composition.Hosting/9.0.0) | Microsoft | MIT |
| [System.Composition.Runtime/9.0.0](https://www.nuget.org/packages/System.Composition.Runtime/9.0.0) | Microsoft | MIT |
| [System.Composition.TypedParts/9.0.0](https://www.nuget.org/packages/System.Composition.TypedParts/9.0.0) | Microsoft | MIT |
| [System.Drawing.Common/8.0.4](https://www.nuget.org/packages/System.Drawing.Common/8.0.4) | Microsoft | MIT |
| [System.IdentityModel.Tokens.Jwt/8.23.0](https://www.nuget.org/packages/System.IdentityModel.Tokens.Jwt/8.23.0) | Microsoft | MIT |
| [System.IO.Hashing/11.0.0](https://www.nuget.org/packages/System.IO.Hashing/11.0.0) | Microsoft | MIT |
| [System.Security.Cryptography.Pkcs/10.0.15](https://www.nuget.org/packages/System.Security.Cryptography.Pkcs/10.0.15) | Microsoft | MIT |
