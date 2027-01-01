# JLPT Trainer Backend

[English](README.md) | [日本語](README.ja.md) | **Tiếng Việt**

API học tiếng Nhật theo cấp N5–N1. Repo gồm kho từ vựng, kanji và ngữ pháp, ôn tập theo lịch SRS, bài luyện từ vựng, xuất PDF và dashboard tiến độ.

Giao diện học nằm ở repo [Vue frontend](https://github.com/trthinh2003/jlpt-trainer-fe-vue/blob/master/README.vi.md).

| Lộ trình | Từ vựng | Ngữ pháp |
| :---: | :---: | :---: |
| [![Lộ trình N5 trên giao diện Vue](docs/screenshots/vi/path-n5.jpg)](docs/screenshots/vi/path-n5.jpg) | [![Kho từ vựng trên giao diện Vue](docs/screenshots/vi/vocabulary.jpg)](docs/screenshots/vi/vocabulary.jpg) | [![Kho ngữ pháp trên giao diện Vue](docs/screenshots/vi/grammar.jpg)](docs/screenshots/vi/grammar.jpg) |

## Kotoba Battle

API chấm các trận đấu từ vựng ở cấp N5, N4 và N3. Trận kéo dài tới khi một bên ngã, hoặc hết thời gian người chơi tự chọn. Dùng script bên dưới để áp hai migration `AddBattles` và `AddBattleDueMode`. Các API Battle cần đăng nhập.

- **Đấu đơn** — Gửi `POST /api/battles` với `{"level":5,"dueOnly":false,"limitSeconds":null}` để bắt đầu. `limitSeconds` nhận từ 30 đến 600, `null` là không giới hạn thời gian. Đặt `dueOnly` thành true để luyện bằng thẻ đến hạn. `GET /api/battles` trả lịch sử cá nhân. Trả lời trong trận giữ nguyên lịch ôn.
- **Đấu bạn bè** — `POST /api/duels` xử lý thao tác trong phòng. SignalR gửi cập nhật bằng Long Polling tại `/api/duels/live`. Môi trường Development mặc định cho phép tạo và vào phòng. Ở môi trường khác, đặt `Battle__AllowNewDuels=true` để bật. Khi phòng kết thúc, `answers` chứa các câu trả lời của chính người gọi để xem lại. Phòng nằm trong bộ nhớ của một tiến trình API và mất khi khởi động lại.

Xem [ghi công và giấy phép](THIRD-PARTY-NOTICES.md) để tra các gói NuGet, nguồn dữ liệu từ điển và điều kiện dùng ClosedXML, QuestPDF Community.

## Chạy local

Cần .NET SDK 10, PostgreSQL và công cụ `dotnet-ef` 10.x. Tạo database phát triển riêng. Trong PowerShell, từ thư mục gốc repo, thay các giá trị mẫu bằng cấu hình local của bạn.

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

Mở Swagger tại `https://localhost:7017/swagger`. Nếu trình duyệt chưa tin chứng chỉ local, chạy `dotnet dev-certs https --trust`. Khi phát triển, Vite chuyển `/api` tới API.

### Phiên đăng nhập

Đăng ký hoặc đăng nhập sẽ đặt phiên vào cookie `HttpOnly`, `SameSite=Strict`. JavaScript không đọc được cookie này và phản hồi JSON không chứa token. Request thay đổi dữ liệu phải kèm header `X-Account-Id` là `userId` của tài khoản đang đăng nhập, thiếu hoặc sai thì API trả `401`. Trong Swagger, gọi `POST /api/auth/login` rồi dán `userId` nhận được vào **Authorize**. `POST /api/auth/logout` xóa cookie.

Giao diện và API phải cùng tên miền, nên API không bật CORS. Ngoài Development, cookie tên `__Host-jlpt_session` và chỉ chạy qua HTTPS. Chỉ đặt `SessionCookie__RequireHttps=false` cho máy thử riêng chưa có HTTPS.

Khách xem được danh sách từ vựng, kanji, ngữ pháp và ảnh từ vựng, tối đa 120 lượt mỗi phút cho một IP (`RateLimits__GuestCatalogPerMinute`). Các phần khác cần tài khoản.

Migration tạo schema và các SQL function của dashboard. Kho học liệu có thể được nhập từ template Excel hoặc thêm qua API. Bài luyện từ vựng cần ít nhất bốn nghĩa khác nhau ở cấp đã chọn.

Áp dụng `AddMockTestAttempts` bằng `./scripts/update-database.ps1` trước khi chạy API mới. Dùng `POST /api/mocktests/attempts` với `level`, `questionCount` và `cardType` tùy chọn (0 từ vựng, 1 Kanji, 2 ngữ pháp, cần migration `AddQuizCardTypes`) để tạo bài luyện có hạn 15 phút. Đọc lại đề bằng `GET /api/mocktests/attempts/{id}`. Khi nộp tại `POST /api/mocktests/attempts/{id}/submit`, gửi `selectedChoices` theo thứ tự đề với chỉ số 0–3 hoặc `null` cho câu bỏ trống. API trả ID để xem kết quả qua `GET /api/mocktests/{id}`. Đường nộp cũ trả HTTP 410. Các kết quả cũ vẫn xem được trong lịch sử và tải được PDF.

Để mở dashboard trên bản cài đặt hiện có, dừng API, chạy `./scripts/update-database.ps1` để áp dụng `AddReviewEvents`, rồi khởi động bản API mới. Migration khôi phục lần ôn gần nhất còn lưu trên mỗi thẻ. Từ đó mỗi lượt chấm tạo một bản ghi lịch sử. Khi gửi lại cùng thẻ và mức chấm, dùng lại UUID `requestId` tùy chọn. `GET /api/dashboard/heatmap` đếm lượt ôn và lượt chơi có ít nhất một câu trả lời theo ngày giờ Việt Nam (UTC+7). Lượt chơi gồm trận một mình, Đấu bạn bè, Vườn từ vựng và Quán đêm yêu quái. Vue báo hai loại sau cùng qua `PUT /api/dashboard/garden-plays/{id}` và `PUT /api/dashboard/stall-plays/{id}`. Migration `AddGamePlays` thêm bảng cho các loại ngoài trận một mình. `GET /api/dashboard/progress` trả mức độ ghi nhớ và điểm bài luyện trung bình theo loại và cấp độ của người đăng nhập.

`GET /api/path-progress` trả vị trí của người đăng nhập trong từng lộ trình, cấp học gần nhất đứng đầu. `PUT /api/path-progress/{level}` lưu tối đa 100 buổi của một cấp. Dùng `5`, `4`, `3` hoặc `2` tương ứng với N5 đến N2. Triển khai API mới trước khi mở chặng đầu N2 trên Vue. Bảng tiến độ hiện có không cần đổi cấu trúc. Mỗi buổi máy chủ giữ bản đi xa hơn và không gỡ dấu hoàn thành, nên gửi lại hoặc gửi cùng lúc từ hai máy đều ra một kết quả. Nội dung bài nằm ở Vue, API chỉ kiểm tra định dạng tên buổi. Migration `AddPathProgress` thêm bảng này.

`GET /api/talk-results` trả các cuộc hội thoại đã xong của người đăng nhập, gồm `id` và `slips` (số lần thử lại). `PUT /api/talk-results` lưu tối đa 100 `results` và giữ số lần thử lại ít nhất. `PUT /api/dashboard/talk-plays/{id}` tính cuộc hội thoại đã xong là ngày học, mỗi `id` một lần. Gửi muộn thì thêm `?secondsAgo=`, tối đa bảy ngày, để tính đúng ngày đã học. Migration `AddTalkResults` thêm bảng này.

Migration `LinkQuizQuestionsToVocabulary` cho phép thêm từ của câu sai hoặc bỏ trống vào bộ ôn đối với đề được cấp mới. Lịch sử vẫn giữ nguyên câu hỏi nếu từ nguồn bị gỡ khỏi kho.

Khi nâng cấp database đã có dữ liệu, migration `StrengthenLearningDataConstraints` xác thực cả dữ liệu cũ. Nếu PostgreSQL báo vi phạm ràng buộc, dùng tên constraint để tìm bản ghi liên quan và xác minh cách xử lý trước khi chạy lại. Các trường hợp cần kiểm tra gồm `user_id` mồ côi, số nét kanji không dương, trạng thái SRS âm, số câu đúng vượt tổng số câu và phiên học kết thúc trước lúc bắt đầu. Migration thêm ràng buộc và giữ nguyên dữ liệu.

Chạy lại `.\scripts\update-database.ps1` khi repo có migration mới. Script áp tất cả migration còn thiếu theo thứ tự, gồm `AddUserCredentialVersion` cần cho tính năng đổi mật khẩu. Nó đọc kết nối từ `ConnectionStrings__DefaultConnection` hoặc `src/JlptTrainer.Api/appsettings.Development.json` khi biến môi trường chưa được đặt. Tài khoản cũ bắt đầu ở phiên bản `0` và giữ mật khẩu hiện tại.

Người học đã đăng nhập có thể gọi `POST /api/reviewcards/batch` với `cardType` (0 cho từ vựng, 1 cho Kanji, 2 cho ngữ pháp) và `referenceIds` chứa từ 1 đến 20 ID cùng loại. Phản hồi trả các ID duy nhất theo `addedIds`, `alreadyAddedIds` và `missingIds`. Gửi lại giữ lịch ôn của thẻ đã có. Route `POST /api/reviewcards/kanji/batch` vẫn nhận riêng danh sách ID Kanji qua `referenceIds`.

`POST /api/reviewcards/{id}/review` bắt buộc có `grade`, kể cả khi chọn `0` (Again). Thiếu trường này, API trả `400` và giữ nguyên lịch ôn.

`GET /api/reviewcards/due` nhận hai bộ lọc tùy chọn `cardType` (0 cho từ vựng, 1 cho Kanji, 2 cho ngữ pháp) và `level` (1 đến 5). API lọc thẻ đến hạn của người đăng nhập trước khi áp dụng `maxCards` (1 đến 100), mặc định là 20.

`GET /api/reviewcards` liệt kê thẻ đã lưu của người đăng nhập, hỗ trợ `cardType`, `level`, `due`, `search`, `pageNumber` và `pageSize`. `DELETE /api/reviewcards/{id}` gỡ thẻ của chủ sở hữu và giữ lịch sử ôn cùng học liệu trong kho.

`DELETE /api/reviewcards/{id}/review/{requestId}` hoàn tác lượt chấm gần nhất của thẻ và trả lại lịch ôn trước đó. API trả `204`, hoặc `409` khi thẻ đã được ôn thêm hay lượt chấm có trước migration `AddReviewUndo`.

## Quên mật khẩu qua Gmail

1. Bật xác minh hai bước cho tài khoản Gmail dùng để gửi rồi tạo App Password. [Hướng dẫn của Google](https://support.google.com/mail/answer/185833).
2. Thêm khối sau vào `src/JlptTrainer.Api/appsettings.Development.json`, giữ các mục cấu hình hiện có. File development đã được Git ignore.

   ```json
   "PasswordReset": {
     "Enabled": true,
     "FrontendOrigin": "http://localhost:5173",
     "GmailAddress": "your-sender@gmail.com",
     "GmailAppPassword": "YOUR_GOOGLE_APP_PASSWORD"
   }
   ```

3. Từ thư mục `backend`, chạy `.\scripts\update-database.ps1` để áp migration `AddPasswordResetFields`, rồi khởi động lại API. Mở **Quên mật khẩu?** trên trang đăng nhập của Vue. Nhập email của tài khoản JLPT Trainer muốn khôi phục. `GmailAddress` là hộp thư gửi.

Backend dùng Gmail SMTP qua STARTTLS ở cổng 587. Khi triển khai, đặt `FrontendOrigin` thành origin HTTPS của Vue và cấp `PasswordReset__GmailAppPassword` qua biến môi trường từ hệ thống quản lý bí mật. Email được gửi qua hàng đợi trong tiến trình API. Nếu API khởi động lại trước khi gửi, người dùng có thể yêu cầu link mới. [Cấu hình SMTP Gmail](https://support.google.com/mail/answer/7104828).

## Đăng nhập bằng Google hoặc GitHub

Cả hai tắt cho đến khi có thông tin cấu hình, và dùng độc lập với nhau.

1. Tạo client loại **Web application** ở [Google Auth Platform](https://console.cloud.google.com/auth/clients) và một [OAuth app trên GitHub](https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/creating-an-oauth-app). Địa chỉ chuyển hướng là `http://localhost:5173/login/google` và `http://localhost:5173/login/github`. Khi triển khai, dùng origin HTTPS trong `PasswordReset:FrontendOrigin`.
2. Thêm vào `src/JlptTrainer.Api/appsettings.Development.json`, hoặc đặt biến môi trường như `ExternalSignIn__Google__ClientSecret`.

   ```json
   "ExternalSignIn": {
     "Google": { "ClientId": "YOUR_ID.apps.googleusercontent.com", "ClientSecret": "YOUR_GOOGLE_SECRET" },
     "GitHub": { "ClientId": "YOUR_GITHUB_ID", "ClientSecret": "YOUR_GITHUB_SECRET" }
   }
   ```

3. Chạy `.\scripts\update-database.ps1` để áp `AddExternalLogins`, rồi khởi động lại API. Trang đăng nhập hiện một nút cho mỗi nhà cung cấp đã cấu hình.

`GET /api/auth/external` liệt kê nhà cung cấp. Vue chạy authorization code flow kèm PKCE và gửi `code`, `codeVerifier` tới `POST /api/auth/external/{provider}`. Phản hồi có `session`, hoặc có `link` với `ticket` hạn 10 phút khi email thuộc một tài khoản có mật khẩu. `POST /api/auth/external/link` nhận `ticket` và `password` của tài khoản đó. Khi đang đăng nhập, người học gắn thêm nhà cung cấp, kể cả khác email, qua `POST /api/auth/external/{provider}/connect` với phản hồi cùng dạng. API chỉ nhận email đã được nhà cung cấp xác minh. `GET /api/auth/sign-in-methods` và `DELETE /api/auth/external/{provider}` dùng để xem và gỡ.

## Nhắc ôn qua email

Người học có thể chọn một giờ trong ngày, theo giờ Việt Nam, để nhận email khi có thẻ đến hạn. Tính năng dùng lại cấu hình Gmail ở trên, nên hãy bật `PasswordReset` trước, rồi đặt `ReviewReminder__Enabled=true` và khởi động lại API. Mặc định là tắt.

Hệ thống bỏ qua địa chỉ sai định dạng hoặc hộp thư bị từ chối (ví dụ `550 5.1.1`) trong phần còn lại của ngày. Hết hạn mức gửi (`550 5.4.5`) và phản hồi không xác định được tính là lỗi dịch vụ. Sau ba lỗi dịch vụ liên tiếp, hệ thống dừng lượt gửi. Lượt sau bắt đầu từ người kế tiếp và có thể thử lại các thư gặp lỗi tạm thời.

`GET /api/review-reminder` trả `available` và `hour` đã chọn. `PUT /api/review-reminder` lưu `hour` từ 0 đến 23, hoặc `null` để tắt. Mỗi người nhận tối đa một email mỗi ngày và chỉ khi có thẻ đến hạn. Nếu API ngừng đúng giờ đó, email vẫn được gửi trong hai giờ kế tiếp, quá mốc này thì bỏ qua ngày đó. Mỗi email có link gọi `POST /api/review-reminder/stop` để tắt nhắc mà không cần đăng nhập. Chỉ chạy một tiến trình API và lưu ý [giới hạn gửi của Gmail](https://support.google.com/mail/answer/22839).

## Quản lý kho học liệu

Chạy `./scripts/update-database.ps1` để áp `AddUserRole` trước khi khởi động API. Tài khoản có sẵn và tài khoản mới mặc định là người học. Ai cũng xem được kho, người đã đăng nhập quản lý bộ ôn cá nhân. Quản lý kho được tạo, nhập và xóa từ vựng, kanji và ngữ pháp dùng chung. Khi xóa mục đang có người ôn, mục đó rời khỏi kho nhưng thẻ của họ vẫn giữ nguyên. `GET /api/auth/me` trả `{ "canManageCatalog": true }` cho quản lý kho và `false` cho người học.

`GET /api/vocabs` nhận `search` tối đa 100 ký tự để tìm theo một phần của từ hoặc cách đọc. Có thể kết hợp `level`, `pageNumber` và `pageSize`. Quản lý kho gọi `PUT /api/vocabs/{id}/content` với `meaning`, `exampleSentence` và `exampleSentenceMeaning` để sửa nghĩa và ví dụ. Gửi `null` để xóa nội dung một ô ví dụ. API trả `204` khi lưu thành công và giữ nguyên ID từ cùng các thẻ ôn đã có.

`GET /api/kanjis` cũng nhận `search` để tìm theo chữ, âm On, âm Kun hoặc nghĩa. `GET /api/grammarpoints` tìm theo mẫu câu hoặc nghĩa. Quản lý kho gọi `PUT /api/kanjis/{id}/content` với `meaning`, `onYomi`, `kunYomi`, hoặc `PUT /api/grammarpoints/{id}/content` với `meaning`, `exampleSentence`, `exampleSentenceMeaning`. Cả hai trả `204` khi lưu và cập nhật nội dung cho các thẻ ôn đã có.

Ngữ pháp trùng khi mẫu câu, nghĩa và cấp JLPT giống nhau. Tạo hoặc sửa thành mục trùng trả `409`. Preview và import tính mục trùng vào `skippedDuplicateCount`. Migration `EnforceUniqueGrammarKeys` yêu cầu xử lý dữ liệu trùng đã có trước khi áp dụng.

Trong Vue, mở **Nhập Excel**, chọn file rồi bấm **Xem trước** trước khi xác nhận. Với Từ vựng, Kanji và Ngữ pháp, quản lý kho gửi multipart `file` đến `POST /api/{catalog}/import/preview` để nhận `totalRows`, `readyCount`, `skippedDuplicateCount` và `errors` kèm số dòng Excel. Xem trước giữ nguyên dữ liệu trong kho. Mỗi file chứa tối đa 5.000 dòng dữ liệu và 50 MB nội dung sau khi giải nén. `POST /api/{catalog}/import` kiểm tra lại file theo dữ liệu hiện tại, ghi các dòng mới hợp lệ và trả số dòng đã ghi qua `successCount`.

Chạy `./scripts/update-database.ps1` để áp `EnforceUniqueVocabKeys` trước khi dùng chức năng thêm và nhập từ vựng. Kiểm tra các cặp từ và cách đọc đang trùng cùng liên kết thẻ ôn và bài luyện trước khi áp migration. Tạo tay gặp cặp đã có trả `409`. Import Excel tính các dòng trùng vào số dòng bỏ qua.

Sau khi đã duyệt các cặp trùng, sao lưu database và dừng API. Chạy `./scripts/update-database.ps1 -MergeIdenticalVocabs` để gộp các bản giống hệt và tạo index trong cùng giao dịch. Các bản khác nghĩa, ví dụ hoặc cấp độ cần xử lý thủ công. Nếu một người học có hai thẻ cho cùng từ, migration giữ lịch ôn gần nhất.

Để cấp quyền cho tài khoản đã đăng ký, chạy SQL sau bằng tài khoản quản trị trên đúng database PostgreSQL. Dùng email của tài khoản cần cấp quyền. Để thu hồi, đặt lại `role` về `0`.

```sql
UPDATE users SET role = 1 WHERE email = lower('manager@example.com');
```

### Ảnh minh họa từ vựng

Chạy `./scripts/update-database.ps1` để áp migration `AddVocabImages`. Cấu hình `Media__S3__Bucket` và `Media__S3__Region` cho API. Dùng IAM role trên máy chủ hoặc đặt `AWS_PROFILE` cho profile local. Bucket private cấp `s3:GetObject`, `s3:PutObject` và `s3:DeleteObject` trên `media/vocab-images/*`. Mỗi môi trường database dùng một bucket riêng. Nếu bucket bật versioning, đặt lifecycle hết hạn cho phiên bản cũ để thu hồi dung lượng.

Quản lý kho dùng `PUT /api/vocabs/{id}/image` với multipart `file` để tải ảnh JPEG, PNG hoặc WebP tối đa 5 MB và 2048 × 2048 px. Dùng `DELETE /api/vocabs/{id}/image` để gỡ ảnh. API từ vựng có trường `hasImage`. Người học đã đăng nhập gọi `GET /api/vocabs/{id}/image` để lấy `{ "url": "..." }` có hạn 5 phút. Khi chưa có ảnh, API trả `204`. Backend mã hóa lại ảnh và dọn file không còn dùng theo lịch.

### Bài học video

Áp migration `AddVideoLessons` để bật kho bài học. API dùng cùng cấu hình S3 với ảnh từ vựng. IAM cần quyền đọc, ghi và xóa object trên `media/video-lessons/*`. Nếu dùng reverse proxy, đặt giới hạn request phù hợp với video 50 MB và phần dữ liệu multipart, đồng thời cấu hình thời gian chờ phù hợp với tốc độ tải lên.

Quản lý kho đăng video MP4 kèm tiêu đề, mô tả và cấp JLPT qua `POST /api/video-lessons` với các trường multipart `title`, `description`, `level`, `file`. Có thể gỡ bài bằng `DELETE /api/video-lessons/{id}`. Người học đăng nhập dùng `GET /api/video-lessons` để duyệt theo `level`, `pageNumber`, `pageSize`, và dùng `GET /api/video-lessons/{id}/playback` để lấy URL phát có hạn 30 phút. Trình duyệt đọc từng phần trực tiếp từ S3 để phát và tua. Ưu tiên MP4 H.264/AAC. Áp `AddLessonVisibility` để quản lý ẩn được từng bài. `PUT /api/video-lessons/{id}/visibility` hoặc `PUT /api/audio-lessons/{id}/visibility` với `{ "isHidden": true }` bỏ bài khỏi danh sách của người học, họ xin phát thì nhận `404`. Quản lý vẫn thấy bài. URL phát đã cấp trước đó còn dùng được tới khi hết hạn.

### Học qua audio

Áp migration `AddAudioLessons` và `AddEnglishLyrics`. API dùng cấu hình S3 của video và cần quyền đọc, ghi, xóa object trên `media/audio-lessons/*`.

Quản lý chọn file audio, nhập LRC rồi bấm **Xem trước lời** trong Vue để kiểm tra mốc trước khi đăng. Bôi đen chữ trong dòng Nhật và dùng **Gắn vào lời** để liên kết với mục từ đã chọn. `POST /api/audio-lessons/preview-lyrics` nhận JSON chứa `lyrics`, cùng `vocabIds` và `englishLyrics` tùy chọn. Bản xem trước và bài đã đăng trả `startMs`, `text`, cùng `links` và `english` nếu có. Mỗi liên kết chứa vị trí và độ dài theo UTF-16, cùng từ, cách đọc và nghĩa. Khi từ bị xóa đồng thời với xuất bản, API trả `409` để quản lý chọn lại.

Quản lý dùng `POST /api/audio-lessons` với multipart `title`, `level`, `audio` (MP3 hoặc WAV tối đa 25 MB), `cover` (JPEG, PNG hoặc WebP tối đa 5 MB và 2048 × 2048 px), `lyrics` (lời LRC có mốc thời gian) và các trường `vocabIds` lặp lại cho 1–20 từ. Trường `englishLyrics` không bắt buộc, nhận lời tiếng Anh dạng LRC. Với bài đã đăng, `PUT /api/audio-lessons/{id}/english-lyrics` nhận `{ "lyrics": "..." }` để thêm hoặc thay lời tiếng Anh, gửi chuỗi trống để xóa. Mỗi mốc của lời tiếng Anh phải có trong lời gốc, sai mốc thì API trả `400`. `DELETE /api/audio-lessons/{id}` gỡ bài nghe. Người học dùng `GET /api/audio-lessons`, `GET /api/audio-lessons/{id}/playback` và `GET /api/audio-lessons/{id}/words`.

## Kiểm tra hoạt động

`GET /api/health/live` cho biết tiến trình đang chạy. `GET /api/health/ready` kiểm tra thêm PostgreSQL và trả `503` khi không kết nối được. Cả hai không cần đăng nhập.

## Kiểm thử

```powershell
dotnet test tests/JlptTrainer.Application.UnitTests
dotnet test JlptTrainer.sln
```

Integration test cần Docker chạy Linux containers. Testcontainers khởi tạo PostgreSQL 16, áp migration và ghi dữ liệu test vào database của container.
