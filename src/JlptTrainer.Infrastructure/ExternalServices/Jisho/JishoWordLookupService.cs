using JlptTrainer.Application.Common.Exceptions;
using JlptTrainer.Application.Common.Interfaces;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace JlptTrainer.Infrastructure.ExternalServices.Jisho
{
    public class JishoWordLookupService(HttpClient httpClient, ILogger<JishoWordLookupService> logger) : IWordLookupService
    {
        public async Task<List<WordLookupResult>> SearchAsync(string keyword, CancellationToken cancellationToken = default)
        {
            JishoApiResponse? response;

            try
            {
                response = await httpClient.GetFromJsonAsync<JishoApiResponse>(
                    $"search/words?keyword={Uri.EscapeDataString(keyword)}",
                    cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException)
            {
                logger.LogWarning(ex, "Jisho lookup failed.");
                throw new ExternalServiceException("Jisho", "Vui lòng thử lại sau.");
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ExternalServiceException("Jisho", "Yêu cầu quá thời gian chờ (timeout).");
            }

            if (response is null || response.Data.Count == 0)
            {
                return [];
            }

            var results = new List<WordLookupResult>();

            foreach (var item in response.Data)
            {
                // 1 entry Jisho có thể có nhiều cách viết (japanese[]) - lấy cách viết đầu tiên
                // làm đại diện chính, đủ dùng cho mục đích gợi ý nhanh.
                var japanese = item.Japanese.FirstOrDefault();
                if (japanese is null)
                {
                    continue;
                }

                var meanings = item.Senses
                    .SelectMany(s => s.EnglishDefinitions)
                    .Distinct()
                    .Take(5) // giới hạn 5 nghĩa đầu
                    .ToList();

                results.Add(new WordLookupResult(
                    Word: japanese.Word ?? japanese.Reading ?? keyword, 
                    Reading: japanese.Reading ?? string.Empty,
                    Meanings: meanings,
                    IsCommon: item.IsCommon ?? false));
            }

            return results;
        }
    }
}
