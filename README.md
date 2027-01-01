# JLPT Trainer Backend

**English** | [日本語](README.ja.md) | [Tiếng Việt](README.vi.md)

An ASP.NET Core API for studying Japanese at JLPT levels N5–N1. It provides vocabulary, kanji, and grammar catalogs, spaced-repetition review, vocabulary quizzes, PDF exports, and a progress dashboard.

The learner interface lives in the companion [Vue frontend](https://github.com/trthinh2003/jlpt-trainer-fe-vue/blob/master/README.md).

| Path | Vocabulary | Grammar |
| :---: | :---: | :---: |
| [![N5 path in the Vue client](docs/screenshots/path-n5.jpg)](docs/screenshots/path-n5.jpg) | [![Vocabulary catalog in the Vue client](docs/screenshots/vocabulary.jpg)](docs/screenshots/vocabulary.jpg) | [![Grammar catalog in the Vue client](docs/screenshots/grammar.jpg)](docs/screenshots/grammar.jpg) |

## Kotoba Battle

The API scores vocabulary rounds for N5, N4 and N3. A round lasts until one side falls, or until the time limit the player picked. Apply `AddBattles` and `AddBattleDueMode` with the migration script below. All battle endpoints require sign-in.

- **Solo** — `POST /api/battles` with `{"level":5,"dueOnly":false,"limitSeconds":null}` starts a round. `limitSeconds` accepts 30 to 600, and `null` turns the timer off. Set `dueOnly` to true to practice due cards. `GET /api/battles` returns the learner’s history. Answers leave the review schedule intact.
- **Friends** — `POST /api/duels` handles room actions. SignalR sends updates via Long Polling at `/api/duels/live`. Creating and joining rooms is enabled by default in Development. Set `Battle__AllowNewDuels=true` to enable it in other environments. Once a room ends, `answers` lists the caller's own answers for review. Rooms live in a single API process and expire on restart.

See [third-party notices](THIRD-PARTY-NOTICES.md) for the NuGet inventory, dictionary attribution, and the conditions for ClosedXML and QuestPDF Community.

## Run locally

Install the .NET 10 SDK, PostgreSQL, and `dotnet-ef` 10.x. Create a development database. From the repository root in PowerShell, replace the example settings with your local values.

```powershell
$env:ConnectionStrings__DefaultConnection = 'Host=localhost;Port=5432;Database=jlpttrainer_dev;Username=YOUR_USER;Password=YOUR_PASSWORD'
$jwtSecretBytes = New-Object byte[] 32
$jwtRandom = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try {
    $jwtRandom.GetBytes($jwtSecretBytes)
    $env:Jwt__Secret = [Convert]::ToBase64String($jwtSecretBytes)
} finally {
    $jwtRandom.Dispose()
}
$env:Jwt__Issuer = 'JlptTrainer.Api'
$env:Jwt__Audience = 'JlptTrainer.Client'
$env:Jwt__ExpiryMinutes = '60'

.\scripts\update-database.ps1

dotnet run --project src/JlptTrainer.Api --launch-profile https
```

Open Swagger at `https://localhost:7017/swagger`. If your browser does not trust the development certificate, run `dotnet dev-certs https --trust`. The Vue development server forwards `/api` to the API.

### Sessions

Registering or signing in sets the session in an `HttpOnly`, `SameSite=Strict` cookie. Scripts cannot read it, and the response body never contains it. Requests that change data must also send `X-Account-Id` with the signed-in account's `userId`, or the API answers `401`. In Swagger, call `POST /api/auth/login`, then paste the returned `userId` under **Authorize**. `POST /api/auth/logout` removes the cookie.

The pages and the API must share one origin, so CORS is off. Outside Development the cookie is named `__Host-jlpt_session` and needs HTTPS. Set `SessionCookie__RequireHttps=false` only for a private test server without HTTPS.

Guests can list vocabulary, kanji and grammar and open word pictures, up to 120 requests a minute for each IP address (`RateLimits__GuestCatalogPerMinute`). Everything else needs an account.

Migrations create the schema and dashboard SQL functions. Add study material through the API or import it from an Excel template. Vocabulary quizzes require at least four distinct meanings at the selected level.

Apply `AddMockTestAttempts` with `./scripts/update-database.ps1` before starting the updated API. Create a 15-minute quiz with `POST /api/mocktests/attempts` using `level`, `questionCount` and an optional `cardType` (0 vocabulary, 1 kanji, 2 grammar). Kanji and grammar need the `AddQuizCardTypes` migration. Resume with `GET /api/mocktests/attempts/{id}`. Submit with `POST /api/mocktests/attempts/{id}/submit` using one `selectedChoices` entry per question (0–3 or `null` for skipped questions). The response is the result ID for `GET /api/mocktests/{id}`. The previous submit route returns HTTP 410. Existing results remain available in history and as PDFs.

To enable the study dashboard on an existing installation, stop the API, run `./scripts/update-database.ps1` to apply `AddReviewEvents`, then restart with the updated API. The migration restores the last recorded review for each existing card. Each new grade creates a history entry. Reuse the optional `requestId` UUID when retrying a review submission with the same card and grade. `DELETE /api/reviewcards/{id}/review/{requestId}` takes back the latest grade of a card and restores its previous schedule. `GET /api/dashboard/heatmap` counts reviews and games with at least one answer by day in Vietnam (UTC+7). Games include solo battles, friend duels, word gardens and yokai night stalls. The Vue app reports the last two through `PUT /api/dashboard/garden-plays/{id}` and `PUT /api/dashboard/stall-plays/{id}`. The `AddGamePlays` migration adds the table for all but solo battles. `GET /api/dashboard/progress` returns card mastery and quiz averages per card type and level for the signed-in user.

`GET /api/path-progress` returns the signed-in user's place in each study path, with the level studied last first. `PUT /api/path-progress/{level}` saves up to 100 lessons of one level. Use `5`, `4`, `3` or `2` for N5 through N2. Deploy the updated API before enabling the first N2 stage in Vue. Existing path tables need no schema change. For each lesson the server keeps the copy that got further and never removes a completed mark, so sending again, or from two devices at once, gives the same result. Lesson content lives in the Vue app. The API only checks the format of lesson names. The `AddPathProgress` migration adds the table.

`GET /api/talk-results` returns the signed-in user's finished conversations as `id` and `slips`. `PUT /api/talk-results` saves up to 100 `results` and keeps the fewest slips for each. `PUT /api/dashboard/talk-plays/{id}` counts a finished conversation as a study day, once per `id`. A result sent late adds `?secondsAgo=`, up to seven days, so the right day counts. The `AddTalkResults` migration adds the table.

The `LinkQuizQuestionsToVocabulary` migration enables adding missed or skipped vocabulary to spaced repetition for newly issued quizzes. Quiz history keeps its original questions even if a vocabulary item is later removed.

When upgrading an existing database, `StrengthenLearningDataConstraints` checks existing rows. If PostgreSQL reports a violation, use the constraint name to identify the affected records and decide how to correct them before retrying. Check for orphaned `user_id` values, nonpositive kanji stroke counts, negative SRS intervals or repetition counts, correct-answer counts outside the question total, and study sessions that end before they start. The migration adds constraints and leaves your data in place.

Run `./scripts/update-database.ps1` whenever there are new migrations. The script applies pending migrations in order, including `AddUserCredentialVersion` for password changes. It reads the database connection from `ConnectionStrings__DefaultConnection`, falling back to `src/JlptTrainer.Api/appsettings.Development.json` for local configuration. Existing accounts start at credential version `0` and keep their passwords.

Signed-in learners can send `POST /api/reviewcards/batch` with `cardType` (0 for vocabulary, 1 for Kanji, 2 for grammar) and `referenceIds`, an array of 1 to 20 IDs from that catalog. The response groups the unique reference IDs into `addedIds`, `alreadyAddedIds`, and `missingIds`. Retrying preserves the schedule of each existing card. `POST /api/reviewcards/kanji/batch` also accepts Kanji IDs with the original `referenceIds` request body.

`POST /api/reviewcards/{id}/review` requires `grade`, including an explicit `0` for Again. Omitting it returns `400` and leaves the schedule unchanged.

`GET /api/reviewcards/due` accepts optional `cardType` (0 for vocabulary, 1 for Kanji, 2 for grammar) and `level` (1 to 5). It filters the signed-in learner's due cards before applying `maxCards` (1 to 100), which defaults to 20.

`GET /api/reviewcards` lists the signed-in learner's saved cards. It accepts `cardType`, `level`, `due`, `search`, `pageNumber` and `pageSize`. `DELETE /api/reviewcards/{id}` removes an owned card and preserves its review history and the shared material.

`DELETE /api/reviewcards/{id}/review/{requestId}` takes back the latest grade of an owned card and restores its previous schedule. It returns `204`, or `409` when the card has been reviewed again or the grade is older than the `AddReviewUndo` migration.

## Password reset with Gmail

1. Enable 2-Step Verification for the Gmail sender account and create an App Password. [Google's App Password guide](https://support.google.com/mail/answer/185833).
2. Add this section to `src/JlptTrainer.Api/appsettings.Development.json` alongside the existing settings. Git ignores this development file.

   ```json
   "PasswordReset": {
     "Enabled": true,
     "FrontendOrigin": "http://localhost:5173",
     "GmailAddress": "your-sender@gmail.com",
     "GmailAppPassword": "YOUR_GOOGLE_APP_PASSWORD"
   }
   ```

3. From the backend repository root, run `./scripts/update-database.ps1` to apply `AddPasswordResetFields`, then restart the API. Open **Forgot password?** on the Vue sign-in page and enter the email for the JLPT Trainer account you want to recover. `GmailAddress` is the sender's mailbox.

The API sends mail through Gmail SMTP over STARTTLS on port 587. For deployment, set `FrontendOrigin` to the Vue app's HTTPS origin and supply `PasswordReset__GmailAppPassword` through a secret manager as an environment variable. The API queues email in memory. If the API restarts before a message is sent, users can request a fresh link. [Gmail SMTP settings](https://support.google.com/mail/answer/7104828).

## Sign in with Google or GitHub

Both are off until you add credentials, and each works without the other.

1. Create a **Web application** client in the [Google Auth Platform](https://console.cloud.google.com/auth/clients) and an [OAuth app on GitHub](https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/creating-an-oauth-app). Set the redirect URI to `http://localhost:5173/login/google` and `http://localhost:5173/login/github`. In production, use the HTTPS origin set in `PasswordReset:FrontendOrigin`.
2. Add the credentials to `src/JlptTrainer.Api/appsettings.Development.json`, or as environment variables such as `ExternalSignIn__Google__ClientSecret`.

   ```json
   "ExternalSignIn": {
     "Google": { "ClientId": "YOUR_ID.apps.googleusercontent.com", "ClientSecret": "YOUR_GOOGLE_SECRET" },
     "GitHub": { "ClientId": "YOUR_GITHUB_ID", "ClientSecret": "YOUR_GITHUB_SECRET" }
   }
   ```

3. Run `./scripts/update-database.ps1` to apply `AddExternalLogins`, then restart the API. The sign-in page shows a button for each configured provider.

`GET /api/auth/external` lists the providers. The Vue app starts the authorization code flow with PKCE and sends the result to `POST /api/auth/external/{provider}` with `code` and `codeVerifier`. The response holds a `session`, or a `link` with a ten-minute `ticket` when the email belongs to an account with a password. `POST /api/auth/external/link` accepts that `ticket` and the account's `password`. A signed-in learner can add a provider with a different email through `POST /api/auth/external/{provider}/connect`, which answers the same way. Only email addresses verified by the provider are accepted. `GET /api/auth/sign-in-methods` and `DELETE /api/auth/external/{provider}` manage linked providers.

## Review reminders by email

Learners can choose an hour of the day, in Vietnam time, to receive an email when review cards are due. The feature reuses the Gmail settings above, so turn on `PasswordReset` first, then set `ReviewReminder__Enabled=true` and restart the API. It is off by default.

The worker skips an invalid address or a rejected mailbox (for example, `550 5.1.1`) for the rest of the day. Sending limits (`550 5.4.5`) and unrecognized replies count as service failures. Three consecutive service failures end the batch. The next run starts with the next recipient and can retry temporary failures.

`GET /api/review-reminder` returns `available` and the chosen `hour`. `PUT /api/review-reminder` saves an `hour` from 0 to 23, or `null` to turn reminders off. Each learner receives at most one email a day, and only when cards are due. If the API is down at that hour, it still sends within the next two hours and skips the day after that. Each email has a link that calls `POST /api/review-reminder/stop` to turn reminders off without signing in. Run a single API instance and check your [Gmail sending limits](https://support.google.com/mail/answer/22839).

## Catalog management

Run `./scripts/update-database.ps1` to apply `AddUserRole` before starting the API. Existing and newly registered accounts are learners by default. Anyone can browse the catalog, and signed-in learners manage their own review cards. A catalog manager can create, import, and delete shared vocabulary, kanji, and grammar. Deleting an item that learners are reviewing removes it from the catalog but keeps their cards. `GET /api/auth/me` returns `{ "canManageCatalog": true }` for managers and `false` for learners.

`GET /api/vocabs` accepts an optional `search` of up to 100 characters to match part of the word or reading. Combine it with `level`, `pageNumber`, and `pageSize`. Catalog managers can update a word's meaning and examples through `PUT /api/vocabs/{id}/content` with `meaning`, `exampleSentence`, and `exampleSentenceMeaning`. Send `null` to clear an example field. Success returns `204`. The word's ID and existing review cards are preserved.

`GET /api/kanjis` also accepts `search` to match the character, On or Kun readings, or meaning. `GET /api/grammarpoints` matches the pattern or meaning. Catalog managers can call `PUT /api/kanjis/{id}/content` with `meaning`, `onYomi`, and `kunYomi`, or `PUT /api/grammarpoints/{id}/content` with `meaning`, `exampleSentence`, and `exampleSentenceMeaning`. Both return `204` on success and update the content shown on existing review cards.

Grammar entries are duplicates when their pattern, meaning, and JLPT level all match. Creating or updating a duplicate returns `409`. Preview and import count duplicates in `skippedDuplicateCount`. Resolve any existing duplicate rows before applying the `EnforceUniqueGrammarKeys` migration.

In Vue, open **Import Excel**, select a workbook, and preview it before confirming. For vocabulary, kanji, and grammar, catalog managers can send the same multipart `file` to `POST /api/{catalog}/import/preview` to get `totalRows`, `readyCount`, `skippedDuplicateCount`, and `errors` with Excel row numbers. The preview leaves the catalog unchanged. A workbook can contain up to 5,000 data rows and 50 MB of uncompressed content. `POST /api/{catalog}/import` checks the workbook against the current catalog, writes valid new rows, and reports the actual `successCount`.

Apply `EnforceUniqueVocabKeys` with `./scripts/update-database.ps1` before using vocabulary creation and import. Review any existing duplicate word and reading pairs and their review card and quiz links before applying the migration. Creating a duplicate returns `409`. Excel import counts duplicate rows as skipped.

After reviewing duplicate pairs, back up the database and stop the API. Run `./scripts/update-database.ps1 -MergeIdenticalVocabs` to merge identical entries and create the index in one transaction. Differences in meaning, examples or level require manual review. If a learner has multiple cards for the same word, the most recently reviewed card takes precedence.

To grant catalog management to an existing account, run the following SQL as a database administrator in the intended PostgreSQL database. Use the account's registered email. To revoke access, set `role` back to `0`.

```sql
UPDATE users SET role = 1 WHERE email = lower('manager@example.com');
```

### Vocabulary images

Apply `AddVocabImages` with `./scripts/update-database.ps1`. To enable S3, set `Media__S3__Bucket` and `Media__S3__Region` for the API. Use an AWS role on the host or set `AWS_PROFILE` to an authorized local profile. The private bucket grants `s3:GetObject`, `s3:PutObject`, and `s3:DeleteObject` on `media/vocab-images/*`. Use one bucket per database environment. For a versioned bucket, configure expiration of noncurrent versions to reclaim their storage.

Managers upload a multipart `file` with `PUT /api/vocabs/{id}/image` or detach it with `DELETE /api/vocabs/{id}/image`. Uploads accept JPEG, PNG and WebP up to 5 MB and 2048 × 2048 px. Vocabulary responses include `hasImage`. Signed-in learners call `GET /api/vocabs/{id}/image` to get `{ "url": "..." }` valid for five minutes or `204` when there is no image. The API re-encodes uploads and removes unused files in the background.

### Video lessons

Apply `AddVideoLessons` to enable the video catalog. This uses the vocabulary image S3 settings. The API's IAM principal needs object read, write, and delete permissions on `media/video-lessons/*`. If using a reverse proxy, configure the request limit to allow a 50 MB video plus multipart overhead and set timeouts suitable for uploads.

Managers publish an MP4 with multipart `title`, `description`, `level`, and `file` at `POST /api/video-lessons` and remove it with `DELETE /api/video-lessons/{id}`. Signed-in users browse `GET /api/video-lessons` with `level`, `pageNumber`, and `pageSize`. They request a 30-minute playback URL from `GET /api/video-lessons/{id}/playback`. Browsers play and seek directly on S3. H.264/AAC in an MP4 container is recommended. Apply `AddLessonVisibility` to let managers hide a single lesson. `PUT /api/video-lessons/{id}/visibility` or `PUT /api/audio-lessons/{id}/visibility` with `{ "isHidden": true }` removes it from learners' lists, and its playback returns `404` to them. Managers still see it. A playback URL issued before that works until it expires.

### Audio lessons

Apply `AddAudioLessons` and `AddEnglishLyrics`, and grant the API object read, write, and delete permissions on `media/audio-lessons/*`.

To check timing before publishing, managers select a local audio file, enter LRC and click **Preview lyrics** in Vue. They can select Japanese text in a lyric line and use **Link to lyrics** to link it to a selected catalog word. `POST /api/audio-lessons/preview-lyrics` accepts JSON with `lyrics` and optional `vocabIds` and `englishLyrics`. Both preview and playback return sorted cues with plain `text`, `startMs` and nullable `links` and `english`. Each link carries `start` and `length` in UTF-16 code units plus the catalog `word` with its reading and meaning. Preview plays local files. A concurrent vocabulary deletion during publish returns `409` so the manager can choose the words again.

Managers publish a lesson through multipart `POST /api/audio-lessons` with `title`, `level`, `audio` (MP3 or WAV up to 25 MB), `cover` (JPEG, PNG or WebP up to 5 MB and 2048 × 2048 px), `lyrics` (timed LRC text), and repeated `vocabIds` fields for 1–20 catalog words. An optional `englishLyrics` field takes the English translation as LRC text. `PUT /api/audio-lessons/{id}/english-lyrics` with `{ "lyrics": "..." }` adds or replaces it on a published lesson, and a blank value removes it. Every English timestamp must exist in the original lyrics, otherwise the API returns `400`. Managers unpublish a lesson with `DELETE /api/audio-lessons/{id}`. Signed-in learners can list lessons and request their playback or vocabulary via the `playback` and `words` endpoints.

## Health checks

`GET /api/health/live` reports whether the process is running. `GET /api/health/ready` also checks PostgreSQL and returns `503` when it is unavailable. Neither requires sign-in.

## Tests

```powershell
dotnet test tests/JlptTrainer.Application.UnitTests
dotnet test JlptTrainer.sln
```

Integration tests require Docker with Linux containers. Testcontainers starts PostgreSQL 16, applies migrations, and writes test data to the container database.
