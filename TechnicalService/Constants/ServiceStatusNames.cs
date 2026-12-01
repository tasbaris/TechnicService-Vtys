using TechnicalService.Models.Enums;

namespace TechnicalService.Constants;

public static class ServiceStatusNames
{
    public static string GetDisplayName(ServiceStatus status) => status switch
    {
        ServiceStatus.Accepted => "Kabul Edildi",
        ServiceStatus.Inspecting => "İnceleniyor",
        ServiceStatus.WaitingForPart => "Parça Bekliyor",
        ServiceStatus.Repairing => "Tamir Ediliyor",
        ServiceStatus.Completed => "Tamamlandı",
        ServiceStatus.Delivered => "Teslim Edildi",
        ServiceStatus.Cancelled => "İptal Edildi",
        _ => status.ToString()
    };
}
