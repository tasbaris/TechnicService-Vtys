using Microsoft.EntityFrameworkCore;
using Npgsql;
namespace TechnicalService.Infrastructure;

public static class DatabaseErrors
{
    public static bool TryDescribe(Exception exception, out string message)
    {
        message = "";
        if (exception is DbUpdateConcurrencyException)
        {
            message = "Kayıt başka bir işlemde değişti. Güncel bilgileri kontrol edip yeniden deneyin.";
            return true;
        }
        var postgres = exception as PostgresException ?? exception.InnerException as PostgresException;
        message = postgres?.SqlState switch
        {
            "23503" => "İlişkili kayıt değişti veya kullanımda. Bilgileri yenileyip yeniden deneyin.",
            "23505" => "Aynı benzersiz bilgiye sahip bir kayıt zaten bulunuyor.",
            "23514" or "23502" or "22001" or "22003" => "Girilen bilgiler veritabanı kurallarına uygun değil. Alanları kontrol edin.",
            "40001" or "40P01" => "Eşzamanlı işlem nedeniyle kayıt yapılamadı. Yeniden deneyin.",
            _ => ""
        };
        return message.Length > 0;
    }
}
