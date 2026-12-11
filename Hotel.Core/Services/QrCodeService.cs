using QRCoder;

namespace Hotel.Core.Services;

public interface IQrCodeService { byte[] Generer(string codeReservation); }

public sealed class QrCodeService : IQrCodeService
{
    public byte[] Generer(string codeReservation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codeReservation);
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(codeReservation, QRCodeGenerator.ECCLevel.Q);
        using var png = new PngByteQRCode(data);
        return png.GetGraphic(8);
    }
}
