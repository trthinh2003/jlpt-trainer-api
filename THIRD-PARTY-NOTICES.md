# JLPT Trainer API · Third-party notices

## Excel and PDF exports

[Dependency injection](src/JlptTrainer.Infrastructure/DependencyInjection.cs) uses ClosedXML and selects QuestPDF Community. Check eligibility for the organization and use case before deploying or redistributing the API.

- **ClosedXML** and its spreadsheet dependencies are distributed under MIT and Apache-2.0 licenses. Preserve the applicable copyright notices, license texts and NOTICE files when redistributing binaries.
- **QuestPDF** 2024.10.3 ships a license selection guide in [PackageLicense.md](https://www.nuget.org/packages/QuestPDF/2024.10.3/License). Use the terms for the installed version and check [eligibility](https://www.questpdf.com/license/) before upgrading.
- **Lato** © 2010–2014 by tyPoland Łukasz Dziedzic, reserved font name “Lato”. QuestPDF includes Lato under the [SIL Open Font License 1.1](https://openfontlicense.org/open-font-license-official-text/). Keep the supplied OFL.txt with redistributed font files.

## Dictionary lookup and media

The [lookup client](src/JlptTrainer.Infrastructure/ExternalServices/Jisho/JishoWordLookupService.cs) retrieves Japanese entries through [Jisho.org](https://jisho.org/) and maps spellings, readings and meanings to API results. JMdict data is provided by the [Electronic Dictionary Research and Development Group](https://www.edrdg.org/wiki/index.php/JMdict-EDICT_Dictionary_Project) under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). Credit the source when displaying these results and follow the [EDRDG licence and attribution instructions](https://www.edrdg.org/edrdg/licence.html) when reusing entries.

The vocabulary, kanji and grammar catalogs imported into the database are adapted from OpenJLPT, JLPT Resources by Jonathan Waller, JMdict, KANJIDIC2 and Tatoeba. The [frontend notices](https://github.com/trthinh2003/jlpt-trainer-fe-vue/blob/master/public/THIRD-PARTY-NOTICES.md#study-library) give their authors, licenses and changes.

Only publish images, videos, recordings, lyrics and worksheets you have rights to share. Record the creator, source, permissions and changes for each item. Follow any attribution and redistribution terms attached to that item.

## External sign-in

The [identity provider client](src/JlptTrainer.Infrastructure/Auth/ExternalIdentityProvider.cs) supports Google and GitHub. The sign-in buttons identify these services in the user interface. Neither provider sponsors or endorses JLPT Trainer.

- **Google** and the Google “G” logo are trademarks of Google LLC. Follow the [Google APIs Terms of Service, section 6](https://developers.google.com/terms) and [Sign in with Google branding guidelines](https://developers.google.com/identity/branding-guidelines). Use the approved full-color “G”, a clear localized label such as “Continue with Google”, and the specified typography and spacing. Give Google at least as much prominence as other third-party sign-in options.
- **GitHub** and the Invertocat logo are trademarks of GitHub, Inc. Follow [GitHub’s logo and usage guidelines](https://brand.github.com/foundations/logo). Use a permitted, unmodified logo to identify the integration and keep it less prominent than the application’s own branding.

## NuGet inventory

The tables use the versions resolved in each project’s `obj/project.assets.json` after `dotnet restore JlptTrainer.sln`. Author and license information comes from the corresponding NuGet package metadata and linked license files. Retain the applicable license texts, copyright notices, third-party notices and Apache NOTICE files with redistributed binaries. Check native assets separately for each publish target.

### API packages

The [API project](src/JlptTrainer.Api/JlptTrainer.Api.csproj) inventory includes transitive and build dependencies.

| Package | Credited authors | License |
| --- | --- | --- |
| [ClosedXML/0.105.1](https://www.nuget.org/packages/ClosedXML/0.105.1) | Jan Havlíček, Francois Botha, Aleksei Pankratev, Manuel de Leon, Amir Ghezelbash | MIT |
| [ClosedXML.Parser/2.0.0](https://www.nuget.org/packages/ClosedXML.Parser/2.0.0) | Jan Havlíček | MIT |
| [DocumentFormat.OpenXml/3.1.1](https://www.nuget.org/packages/DocumentFormat.OpenXml/3.1.1) | Microsoft | MIT |
| [DocumentFormat.OpenXml.Framework/3.1.1](https://www.nuget.org/packages/DocumentFormat.OpenXml.Framework/3.1.1) | Microsoft | MIT |
| [ExcelNumberFormat/1.1.0](https://www.nuget.org/packages/ExcelNumberFormat/1.1.0) | ExcelNumberFormat developers | MIT |
| [RBush.Signed/4.0.0](https://www.nuget.org/packages/RBush.Signed/4.0.0) | viceroypenguin | MIT |
| [SixLabors.Fonts/1.0.0](https://www.nuget.org/packages/SixLabors.Fonts/1.0.0) | Six Labors and contributors | Apache-2.0 |
| [System.IO.Packaging/8.0.1](https://www.nuget.org/packages/System.IO.Packaging/8.0.1) | Microsoft | MIT |
| [AWSSDK.Core/4.1.1.1](https://www.nuget.org/packages/AWSSDK.Core/4.1.1.1) | Amazon Web Services | Apache-2.0 |
| [AWSSDK.Extensions.Numerics/4.1.0](https://www.nuget.org/packages/AWSSDK.Extensions.Numerics/4.1.0) | Amazon Web Services | Apache-2.0 |
| [AWSSDK.S3/4.1.2](https://www.nuget.org/packages/AWSSDK.S3/4.1.2) | Amazon Web Services | Apache-2.0 |
| [BCrypt.Net-Next/4.0.3](https://www.nuget.org/packages/BCrypt.Net-Next/4.0.3) | Chris McKee, Ryan D. Emerle, Damien Miller | [MIT](https://github.com/BcryptNet/bcrypt.net/blob/main/licence.txt) |
| [Dapper/2.1.35](https://www.nuget.org/packages/Dapper/2.1.35) | Sam Saffron,Marc Gravell,Nick Craver | Apache-2.0 |
| [EFCore.NamingConventions/10.0.1](https://www.nuget.org/packages/EFCore.NamingConventions/10.0.1) | Shay Rojansky | Apache-2.0 |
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
| [Microsoft.OpenApi/1.6.14](https://www.nuget.org/packages/Microsoft.OpenApi/1.6.14) | Microsoft | MIT |
| [Microsoft.VisualStudio.SolutionPersistence/1.0.52](https://www.nuget.org/packages/Microsoft.VisualStudio.SolutionPersistence/1.0.52) | Microsoft | MIT |
| [Mono.TextTemplating/3.0.0](https://www.nuget.org/packages/Mono.TextTemplating/3.0.0) | Mikayla Hutchinson | MIT |
| [Newtonsoft.Json/13.0.4](https://www.nuget.org/packages/Newtonsoft.Json/13.0.4) | James Newton-King | MIT |
| [Npgsql/10.0.3](https://www.nuget.org/packages/Npgsql/10.0.3) | Shay Rojansky,Nikita Kazmin,Brar Piening,Nino Floris,Yoh Deadfall,Austin Drenski,Emil Lenngren,Francisco Figueiredo Jr.,Kenji Uno | PostgreSQL |
| [Npgsql.EntityFrameworkCore.PostgreSQL/10.0.3](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/10.0.3) | Shay Rojansky,Austin Drenski,Yoh Deadfall | PostgreSQL |
| [QuestPDF/2024.10.3](https://www.nuget.org/packages/QuestPDF/2024.10.3) | MarcinZiabek | [Community (MIT), Professional or Enterprise](https://www.nuget.org/packages/QuestPDF/2024.10.3/License) |
| [SkiaSharp/4.157.0](https://www.nuget.org/packages/SkiaSharp/4.157.0) | Microsoft | MIT |
| [SkiaSharp.NativeAssets.Linux.NoDependencies/4.157.0](https://www.nuget.org/packages/SkiaSharp.NativeAssets.Linux.NoDependencies/4.157.0) | Microsoft | MIT |
| [SkiaSharp.NativeAssets.macOS/4.157.0](https://www.nuget.org/packages/SkiaSharp.NativeAssets.macOS/4.157.0) | Microsoft | MIT |
| [SkiaSharp.NativeAssets.Win32/4.157.0](https://www.nuget.org/packages/SkiaSharp.NativeAssets.Win32/4.157.0) | Microsoft | MIT |
| [Swashbuckle.AspNetCore/6.9.0](https://www.nuget.org/packages/Swashbuckle.AspNetCore/6.9.0) | domaindrivendev | MIT |
| [Swashbuckle.AspNetCore.Swagger/6.9.0](https://www.nuget.org/packages/Swashbuckle.AspNetCore.Swagger/6.9.0) | domaindrivendev | MIT |
| [Swashbuckle.AspNetCore.SwaggerGen/6.9.0](https://www.nuget.org/packages/Swashbuckle.AspNetCore.SwaggerGen/6.9.0) | domaindrivendev | MIT |
| [Swashbuckle.AspNetCore.SwaggerUI/6.9.0](https://www.nuget.org/packages/Swashbuckle.AspNetCore.SwaggerUI/6.9.0) | domaindrivendev | MIT |
| [System.CodeDom/6.0.0](https://www.nuget.org/packages/System.CodeDom/6.0.0) | Microsoft | MIT |
| [System.Composition/9.0.0](https://www.nuget.org/packages/System.Composition/9.0.0) | Microsoft | MIT |
| [System.Composition.AttributedModel/9.0.0](https://www.nuget.org/packages/System.Composition.AttributedModel/9.0.0) | Microsoft | MIT |
| [System.Composition.Convention/9.0.0](https://www.nuget.org/packages/System.Composition.Convention/9.0.0) | Microsoft | MIT |
| [System.Composition.Hosting/9.0.0](https://www.nuget.org/packages/System.Composition.Hosting/9.0.0) | Microsoft | MIT |
| [System.Composition.Runtime/9.0.0](https://www.nuget.org/packages/System.Composition.Runtime/9.0.0) | Microsoft | MIT |
| [System.Composition.TypedParts/9.0.0](https://www.nuget.org/packages/System.Composition.TypedParts/9.0.0) | Microsoft | MIT |
| [System.IdentityModel.Tokens.Jwt/8.23.0](https://www.nuget.org/packages/System.IdentityModel.Tokens.Jwt/8.23.0) | Microsoft | MIT |
| [System.IO.Hashing/11.0.0](https://www.nuget.org/packages/System.IO.Hashing/11.0.0) | Microsoft | MIT |

The BCrypt.Net-Next 4.0.3 package metadata spells the .NET port author’s surname “Emerl”. The table follows the spelling “Emerle” in the [copyright notice](https://github.com/BcryptNet/bcrypt.net/blob/main/licence.txt).

### Direct test dependencies

These additional packages are referenced by the [unit tests](tests/JlptTrainer.Application.UnitTests/JlptTrainer.Application.UnitTests.csproj) or [integration tests](tests/JlptTrainer.Api.IntegrationTests/JlptTrainer.Api.IntegrationTests.csproj). [Directory.Packages.props](Directory.Packages.props) sets their versions. The integration tests also use ClosedXML, listed above.

| Package | Authors in package metadata | License |
| --- | --- | --- |
| [coverlet.collector/6.0.2](https://www.nuget.org/packages/coverlet.collector/6.0.2) | tonerdo | MIT |
| [FluentAssertions/7.2.0](https://www.nuget.org/packages/FluentAssertions/7.2.0) | Dennis Doomen, Jonas Nyrup | Apache-2.0 |
| [Microsoft.AspNetCore.Mvc.Testing/10.0.15](https://www.nuget.org/packages/Microsoft.AspNetCore.Mvc.Testing/10.0.15) | Microsoft | MIT |
| [Microsoft.EntityFrameworkCore.InMemory/10.0.15](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.InMemory/10.0.15) | Microsoft | MIT |
| [Microsoft.NET.Test.Sdk/18.12.0](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/18.12.0) | Microsoft | MIT |
| [NSubstitute/6.0.0](https://www.nuget.org/packages/NSubstitute/6.0.0) | Anthony Egerton, David Tchepak, Alexandr Nikitin, Oleksandr Povar | BSD-3-Clause |
| [Testcontainers.PostgreSql/4.17.0](https://www.nuget.org/packages/Testcontainers.PostgreSql/4.17.0) | Andre Hofmeister and contributors | MIT |
| [xunit/2.9.2](https://www.nuget.org/packages/xunit/2.9.2) | jnewkirk, bradwilson | Apache-2.0 |
| [xunit.runner.visualstudio/2.8.2](https://www.nuget.org/packages/xunit.runner.visualstudio/2.8.2) | jnewkirk, bradwilson | Apache-2.0 |

## Migration tool and database server

| Component | Author or copyright holders | License | Version source |
| --- | --- | --- | --- |
| [dotnet-ef/10.0.15](https://www.nuget.org/packages/dotnet-ef/10.0.15) | Microsoft | MIT | The [migration script](scripts/update-database.ps1) calls `dotnet ef`. The version shown was reported by `dotnet ef --version` during this review. The [setup guide](README.md) specifies 10.x. |
| [PostgreSQL 16](https://www.postgresql.org/docs/16/) | The PostgreSQL Global Development Group and The Regents of the University of California | [PostgreSQL License](https://www.postgresql.org/about/licence/) | The [integration test fixture](tests/JlptTrainer.Api.IntegrationTests/Infrastructure/CustomWebApplicationFactory.cs) uses `postgres:16-alpine`. The tag selects a major version for tests only. |

The PostgreSQL entry covers the database server. If redistributing a container image, check the notices for its operating system and other bundled components separately.
