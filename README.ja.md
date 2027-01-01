# JLPT Trainer バックエンド

[English](README.md) | **日本語** | [Tiếng Việt](README.vi.md)

JLPT N5〜N1 の学習を支援する ASP.NET Core API です。語彙・漢字・文法の教材、間隔反復による復習、語彙クイズ、結果の PDF 出力、学習進捗ダッシュボードを提供します。

学習画面は別リポジトリの [Vue フロントエンド](https://github.com/trthinh2003/jlpt-trainer-fe-vue/blob/master/README.ja.md)にあります。

| コース | 語彙 | 文法 |
| :---: | :---: | :---: |
| [![Vue 版の N5 コース](docs/screenshots/path-n5.jpg)](docs/screenshots/path-n5.jpg) | [![Vue 版の語彙一覧](docs/screenshots/vocabulary.jpg)](docs/screenshots/vocabulary.jpg) | [![Vue 版の文法一覧](docs/screenshots/grammar.jpg)](docs/screenshots/grammar.jpg) |

## Kotoba Battle

API は N5・N4・N3 の語彙を使った対戦を採点します。どちらかが倒れるか、プレイヤーが選んだ制限時間が切れると終了します。下記のスクリプトで `AddBattles` と `AddBattleDueMode` を適用してください。各 API の利用にはログインが必要です。

- **ひとりで練習** — `POST /api/battles` に `{"level":5,"dueOnly":false,"limitSeconds":null}` を送信します。`limitSeconds` は 30〜600 秒で、`null` なら制限時間なしです。`dueOnly` を true にすると、復習期限を迎えたカードで練習できます。`GET /api/battles` で自分の履歴を取得できます。対戦中の回答は復習日程に影響しません。
- **友達と対戦** — ルーム操作には `POST /api/duels` を使います。SignalR は `/api/duels/live` でロングポーリングによる更新を配信します。Development ではルームの作成と入室が既定で有効です。他の環境では `Battle__AllowNewDuels=true` で有効にします。ルーム終了後は `answers` に自分の解答だけが入り、復習に使えます。ルームは単一の API プロセスのメモリに保持され、再起動時に消えます。

NuGet パッケージ、辞書データの出典、ClosedXML と QuestPDF Community の利用条件は[クレジットとライセンス](THIRD-PARTY-NOTICES.md)を参照してください。

## ローカルでの実行

.NET 10 SDK、PostgreSQL、`dotnet-ef` 10.x が必要です。開発用データベースを作成し、リポジトリのルートで PowerShell を開きます。以下のサンプルをローカル環境に合わせて変更してください。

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

Swagger は `https://localhost:7017/swagger` で開けます。ブラウザーが開発用証明書を信頼していない場合は、`dotnet dev-certs https --trust` を実行してください。Vue の開発サーバーは `/api` を API に転送します。

### セッション

アカウント登録またはログインをすると、セッションが `HttpOnly`・`SameSite=Strict` の Cookie に保存されます。スクリプトからは読み取れず、レスポンス本文にも含まれません。データを変更するリクエストには、ログイン中のアカウントの `userId` を `X-Account-Id` ヘッダーで送る必要があります。ない場合や一致しない場合、API は `401` を返します。Swagger では `POST /api/auth/login` を実行し、返された `userId` を **Authorize** に貼り付けてください。`POST /api/auth/logout` で Cookie を削除します。

画面と API は同じオリジンで公開する必要があり、CORS は無効です。Development 以外では Cookie 名が `__Host-jlpt_session` になり、HTTPS が必要です。`SessionCookie__RequireHttps=false` は、HTTPS のない非公開のテスト環境でだけ使ってください。

ログインしていない人も語彙・漢字・文法の一覧と単語の画像を見られます。上限は IP アドレスごとに 1 分間 120 回です（`RateLimits__GuestCatalogPerMinute`）。それ以外の機能にはアカウントが必要です。

マイグレーションはデータベーススキーマとダッシュボード用の SQL 関数を作成します。教材は API から追加するか、Excel テンプレートを使ってインポートできます。語彙クイズには、選択したレベルに異なる意味が 4 種類以上必要です。

新しい API を起動する前に、`./scripts/update-database.ps1` で `AddMockTestAttempts` を適用します。`POST /api/mocktests/attempts` に `level`、`questionCount`、任意の `cardType`（0 は単語、1 は漢字、2 は文法。`AddQuizCardTypes` マイグレーションが必要）を送ると、制限時間 15 分のクイズを開始できます。`GET /api/mocktests/attempts/{id}` で再開し、`POST /api/mocktests/attempts/{id}/submit` に各問題の選択肢番号（0〜3、未回答は `null`）を `selectedChoices` として送信します。返された結果 ID は `GET /api/mocktests/{id}` で使います。旧提出 API は HTTP 410 を返します。過去の結果は履歴と PDF で引き続き確認できます。

既存環境で学習進捗画面を有効にするには、API を停止し、`./scripts/update-database.ps1` で `AddReviewEvents` を適用してから、新しい API を起動します。各カードの最後の復習日時が履歴に移行され、その後は評価ごとに 1 件記録されます。同じカードと評価を再送する場合は、任意の UUID `requestId` を再利用します。`GET /api/dashboard/heatmap` はベトナム時間（UTC+7）の日付別に、復習回数と 1 問以上回答したゲームの回数を返します。ゲームには 1 人用バトル、友達との対戦、単語の庭、あやかし屋台が含まれます。庭と屋台は Vue が `PUT /api/dashboard/garden-plays/{id}` と `PUT /api/dashboard/stall-plays/{id}` で記録します。1 人用バトル以外の記録には `AddGamePlays` マイグレーションが必要です。`GET /api/dashboard/progress` はログインユーザーの習熟度と、種類・レベル別のクイズ平均点を返します。

`GET /api/path-progress` は、ログインユーザーの各レベルの学習コースの進み具合を、最後に学習したレベルから順に返します。`PUT /api/path-progress/{level}` は 1 つのレベルのレッスンを最大 100 件保存します。N5 から N2 までの各レベルには順に `5`、`4`、`3`、`2` を指定します。Vue で N2 の最初のステージを公開する前に API を更新してください。既存の進捗テーブルの変更は不要です。サーバーはレッスンごとに進んでいる方を残し、完了の印は消しません。そのため、再送しても 2 台の端末から同時に送っても結果は同じです。レッスンの内容は Vue 側にあり、API はレッスン名の形式だけを確認します。テーブルは `AddPathProgress` マイグレーションで追加されます。

`GET /api/talk-results` は、ログインユーザーが終えた会話を `id` と `slips`（言い直した回数）で返します。`PUT /api/talk-results` は最大 100 件の `results` を保存し、会話ごとに最も少ない回数を残します。`PUT /api/dashboard/talk-plays/{id}` は終えた会話を学習日として記録し、同じ `id` は一度だけ数えます。送信が遅れた場合は `?secondsAgo=`（最大 7 日）を付けると、会話を終えた日に記録されます。テーブルは `AddTalkResults` マイグレーションで追加されます。

`LinkQuizQuestionsToVocabulary` の適用後に作成したクイズでは、誤答・未回答の語彙を復習に追加できます。元の語彙を教材から削除しても、履歴には出題された問題が残ります。

既存のデータベースを更新する際は、`StrengthenLearningDataConstraints` が既存データの制約違反を検証します。PostgreSQL から違反が報告された場合は、制約名で対象レコードを特定し、修正方法を確認してから再実行してください。主な確認対象は、存在しないユーザーを参照する `user_id`、画数が 0 以下の漢字、負の復習間隔や反復回数、問題数の範囲外の正答数、開始時刻より前に終了する学習セッションです。マイグレーションは制約を追加し、既存データを保持します。

新しいマイグレーションが追加されたら `./scripts/update-database.ps1` を再実行してください。パスワード変更に必要な `AddUserCredentialVersion` を含め、未適用のマイグレーションを順に適用します。接続設定は `ConnectionStrings__DefaultConnection` から取得し、未設定の場合は `src/JlptTrainer.Api/appsettings.Development.json` のローカル設定を使用します。既存アカウントの認証情報のバージョンは `0` から始まり、現在のパスワードを引き続き使えます。

ログインした学習者は `POST /api/reviewcards/batch` で `cardType`（語彙は 0、漢字は 1、文法は 2）と同じ種類の教材 ID を 1〜20 件含む `referenceIds` を送信できます。重複を除いた教材 ID は、新規追加の `addedIds`、登録済みの `alreadyAddedIds`、見つからない `missingIds` に分けて返ります。再送しても既存カードの復習予定は保持されます。`POST /api/reviewcards/kanji/batch` では従来どおり `referenceIds` に漢字 ID を指定できます。

`POST /api/reviewcards/{id}/review` には `grade` が必須です。Again の場合も `0` を指定します。省略すると `400` が返り、復習予定は変わりません。

`GET /api/reviewcards/due` では、`cardType`（語彙は 0、漢字は 1、文法は 2）と `level`（1〜5）を任意で指定できます。ログインした学習者の復習期限を迎えたカードを絞り込んでから、既定値が 20 の `maxCards`（1〜100）を適用します。

`GET /api/reviewcards` でログイン中の学習者が保存したカードを取得できます。`cardType`、`level`、`due`、`search`、`pageNumber`、`pageSize` を指定できます。`DELETE /api/reviewcards/{id}` は自分のカードを削除し、復習履歴と共有教材を保持します。

`DELETE /api/reviewcards/{id}/review/{requestId}` は自分のカードの直近の評価を取り消し、以前の復習予定に戻します。成功時は `204` を返します。その後に再び復習した場合や、`AddReviewUndo` 適用前の評価の場合は `409` を返します。

## Gmail でパスワードを再設定

1. 送信用 Gmail アカウントで 2 段階認証を有効にし、アプリ パスワードを作成します。[Google の設定ガイド](https://support.google.com/mail/answer/185833)
2. 以下のセクションを `src/JlptTrainer.Api/appsettings.Development.json` の既存設定に追加します。この開発用ファイルは Git の追跡対象外です。

   ```json
   "PasswordReset": {
     "Enabled": true,
     "FrontendOrigin": "http://localhost:5173",
     "GmailAddress": "your-sender@gmail.com",
     "GmailAppPassword": "YOUR_GOOGLE_APP_PASSWORD"
   }
   ```

3. バックエンドのルートから `./scripts/update-database.ps1` を実行して `AddPasswordResetFields` を適用し、API を再起動します。Vue のログイン画面で **Forgot password?**（パスワードをお忘れですか？）を選び、再設定したい JLPT Trainer アカウントのメールアドレスを入力します。`GmailAddress` は送信用のメールアドレスです。

API は Gmail の SMTP サーバーにポート 587 の STARTTLS で接続します。デプロイ時は `FrontendOrigin` に Vue アプリの HTTPS オリジンを設定し、`PasswordReset__GmailAppPassword` をシークレット管理システムから環境変数として渡します。メールは API プロセス内のメモリキューに入ります。送信前に API が再起動した場合は、再設定リンクをもう一度リクエストできます。[Gmail の SMTP 設定](https://support.google.com/mail/answer/7104828)

## Google・GitHub でログイン

認証情報を設定するまで無効です。どちらか一方だけでも使えます。

1. [Google Auth Platform](https://console.cloud.google.com/auth/clients) で **Web application** クライアントを、[GitHub で OAuth app](https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/creating-an-oauth-app) を作成します。リダイレクト URI は `http://localhost:5173/login/google` と `http://localhost:5173/login/github` です。本番環境では `PasswordReset:FrontendOrigin` の HTTPS オリジンを使います。
2. `src/JlptTrainer.Api/appsettings.Development.json` に追加するか、`ExternalSignIn__Google__ClientSecret` などの環境変数で渡します。

   ```json
   "ExternalSignIn": {
     "Google": { "ClientId": "YOUR_ID.apps.googleusercontent.com", "ClientSecret": "YOUR_GOOGLE_SECRET" },
     "GitHub": { "ClientId": "YOUR_GITHUB_ID", "ClientSecret": "YOUR_GITHUB_SECRET" }
   }
   ```

3. `./scripts/update-database.ps1` で `AddExternalLogins` を適用し、API を再起動します。設定済みのプロバイダーのボタンがログイン画面に表示されます。

`GET /api/auth/external` はプロバイダーの一覧を返します。Vue は PKCE 付きの認可コードフローを開始し、`code` と `codeVerifier` を `POST /api/auth/external/{provider}` に送ります。応答は `session`、またはそのメールアドレスにパスワード付きのアカウントがある場合は 10 分間有効な `ticket` を含む `link` です。`POST /api/auth/external/link` は `ticket` とアカウントの `password` を受け取ります。ログイン中の学習者は `POST /api/auth/external/{provider}/connect` で、別のメールアドレスのプロバイダーも連携できます。応答の形式は同じです。プロバイダーが確認済みのメールアドレスだけを受け付けます。`GET /api/auth/sign-in-methods` と `DELETE /api/auth/external/{provider}` で連携を確認・解除できます。

## 復習リマインダーメール

学習者は時刻（ベトナム時間）を選び、復習予定のカードがある日にメールを受け取れます。上記の Gmail 設定を利用するため、先に `PasswordReset` を有効にし、`ReviewReminder__Enabled=true` を設定して API を再起動してください。初期設定では無効です。

アドレスの形式が正しくない場合や宛先のメールボックスが拒否された場合（例 `550 5.1.1`）、その日はその宛先への送信を見送ります。送信上限の超過（`550 5.4.5`）や判別できない応答はサービスのエラーとして扱います。サービスのエラーが 3 回続くとその回の処理を終了します。次回は次の宛先から処理し、一時的なエラーがあった宛先にも再送できます。

`GET /api/review-reminder` は `available` と選択した `hour` を返します。`PUT /api/review-reminder` では 0〜23 の `hour`、または停止する場合は `null` を保存します。メールは 1 人につき 1 日 1 通までで、復習予定のカードがある場合にのみ送信します。その時刻に API が停止していても 2 時間以内に復旧すれば送信し、それを過ぎた日は送信しません。メール内のリンクは `POST /api/review-reminder/stop` を呼び出し、ログインせずに停止できます。API は 1 インスタンスで実行し、[Gmail の送信制限](https://support.google.com/mail/answer/22839)を確認してください。

## 教材の管理

API の起動前に `./scripts/update-database.ps1` を実行し、`AddUserRole` を適用します。既存のアカウントと新規登録アカウントには、既定で学習者の権限が割り当てられます。教材は誰でも閲覧でき、ログインしたユーザーは自分の復習カードを管理できます。教材管理者は、共有の語彙・漢字・文法の追加、インポート、削除を行えます。復習中の学習者がいる教材を削除すると教材一覧からは外れますが、学習者のカードは残ります。`GET /api/auth/me` は教材管理者には `{ "canManageCatalog": true }`、学習者には `false` を返します。

`GET /api/vocabs` では、最大100文字の `search` を指定して、表記や読みを部分一致で検索できます。`level`、`pageNumber`、`pageSize` も併用できます。教材管理者は `PUT /api/vocabs/{id}/content` で `meaning`、`exampleSentence`、`exampleSentenceMeaning` を更新できます。例文や訳文を消すには `null` を送ります。更新に成功すると `204` が返り、語彙の ID と既存の復習カードは保持されます。

`GET /api/kanjis` の `search` は漢字、音読み、訓読み、意味を検索し、`GET /api/grammarpoints` では文型と意味を検索します。教材管理者は `PUT /api/kanjis/{id}/content` で `meaning`、`onYomi`、`kunYomi` を更新できます。`PUT /api/grammarpoints/{id}/content` では `meaning`、`exampleSentence`、`exampleSentenceMeaning` を更新できます。成功時は `204` が返り、既存の復習カードにも更新が反映されます。

文型・意味・JLPT レベルがすべて一致する文法項目は重複として扱います。作成や更新で重複が発生すると `409` が返ります。プレビューとインポートでは重複行を `skippedDuplicateCount` に含めます。`EnforceUniqueGrammarKeys` マイグレーションを適用する前に、既存の重複を解消してください。

Vue では Excel ファイルを選び、プレビューで結果を確認してからインポートを確定します。語彙・漢字・文法の教材管理者は、`POST /api/{catalog}/import/preview` に multipart の `file` を送信できます。レスポンスには `totalRows`、`readyCount`、`skippedDuplicateCount`、Excel の行番号付きの `errors` が含まれます。プレビューでは教材を保存しません。1 ファイルの上限は、データ 5,000 行、展開後 50 MB です。`POST /api/{catalog}/import` は最新の教材データを使ってファイルを再検証し、有効な新規行を保存して、実際の保存件数を `successCount` で返します。

語彙の追加やインポートを使う前に `./scripts/update-database.ps1` で `EnforceUniqueVocabKeys` を適用してください。表記と読みが重複する既存語彙がある場合は、関連する復習カードやクイズの参照を含めて確認してから適用します。重複する語彙の追加は `409` を返し、Excel インポートでは該当行をスキップ件数に含めます。

重複を確認した後、データベースをバックアップして API を停止します。`./scripts/update-database.ps1 -MergeIdenticalVocabs` を実行すると、内容が一致する語彙の統合とインデックスの作成が同じトランザクションで行われます。意味、例文、例文の訳、レベルが異なる項目は個別に確認してください。同じ学習者のカードが重複する場合は、最後に復習したカードのスケジュールを採用します。

既存のアカウントに教材管理の権限を付与するには、対象の PostgreSQL データベースで、データベース管理者として以下の SQL を実行します。メールアドレスは対象アカウントの登録アドレスに置き換えてください。権限を取り消すには `role` を `0` に戻します。

```sql
UPDATE users SET role = 1 WHERE email = lower('manager@example.com');
```

### 語彙の画像

`./scripts/update-database.ps1` で `AddVocabImages` を適用します。API に `Media__S3__Bucket` と `Media__S3__Region` を設定します。実行環境の IAM ロール、またはローカルの `AWS_PROFILE` を使用します。非公開バケットの `media/vocab-images/*` に `s3:GetObject`、`s3:PutObject`、`s3:DeleteObject` を付与します。DB 環境ごとにバケットを分け、バージョニングを有効にする場合は旧バージョンの有効期限を設定します。

管理者は `PUT /api/vocabs/{id}/image` に multipart の `file` を送信し、`DELETE /api/vocabs/{id}/image` で画像を解除します。JPEG、PNG、WebP の上限は 5 MB、2048 × 2048 px です。語彙 API は `hasImage` を返します。ログイン済みユーザーは `GET /api/vocabs/{id}/image` で有効期限 5 分の URL を取得できます。画像がない場合は `204` です。

### 動画レッスン

`AddVideoLessons` を適用します。語彙画像と同じ S3 設定を使用し、`media/video-lessons/*` にオブジェクトの読み取り・書き込み・削除権限を付与します。リバースプロキシを使用する場合は、50 MB の動画と multipart の付加データを受け取れるように設定します。

管理者は `POST /api/video-lessons` に multipart の `title`、`description`、`level`、`file` を送信し、`DELETE /api/video-lessons/{id}` で公開を取り消せます。ログイン済みユーザーは一覧と `GET /api/video-lessons/{id}/playback` を利用できます。再生 URL の有効期限は 30 分です。H.264/AAC の MP4 を推奨します。`AddLessonVisibility` を適用すると、管理者はレッスンごとに表示を切り替えられます。`PUT /api/video-lessons/{id}/visibility` または `PUT /api/audio-lessons/{id}/visibility` に `{ "isHidden": true }` を送ると、学習者の一覧から外れ、再生の要求には `404` を返します。管理者には引き続き表示されます。発行済みの再生 URL は有効期限まで使えます。

### 音声レッスン

`AddAudioLessons` と `AddEnglishLyrics` を適用し、API に `media/audio-lessons/*` の読み取り・書き込み・削除権限を付与します。管理者は音声（MP3 または WAV、最大 25 MB）、画像（JPEG、PNG、WebP、最大 5 MB と 2048 × 2048 px）、タイムスタンプ付き LRC と語彙 1〜20 件を登録します。学習者は再生に合わせて歌詞を読み、再生後に語彙を復習リストへ追加できます。

公開前に音声ファイルを選び、LRC を入力して **Preview lyrics** を押すと同期を確認できます。日本語の歌詞を範囲選択して **Link to lyrics** を押すと、選択済みの語彙を関連付けられます。`POST /api/audio-lessons/preview-lyrics` は JSON の `lyrics` と任意の `vocabIds`、`englishLyrics` を受け取ります。プレビューと公開済みレッスンの再生データには `startMs` と `text` のほか、語彙リンクがある場合は `links`、英訳がある場合は `english` が含まれます。公開中に語彙が同時に削除された場合、API は `409` を返します。

英訳は任意で、公開時に `englishLyrics` として LRC 形式で送ります。公開済みのレッスンには `PUT /api/audio-lessons/{id}/english-lyrics` に `{ "lyrics": "..." }` を送って追加や変更ができ、空の値で削除します。英訳のタイムスタンプは元の歌詞にあるものだけを使えます。それ以外は `400` を返します。

## ヘルスチェック

`GET /api/health/live` はプロセスの稼働を確認します。`GET /api/health/ready` は PostgreSQL への接続も確認し、接続できない場合は `503` を返します。どちらもログインは不要です。

## テスト

```powershell
dotnet test tests/JlptTrainer.Application.UnitTests
dotnet test JlptTrainer.sln
```

統合テストには、Linux コンテナを実行できる Docker が必要です。Testcontainers が PostgreSQL 16 のコンテナを起動し、マイグレーションを適用して、そのデータベースにテストデータを書き込みます。
