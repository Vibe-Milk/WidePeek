# WidePeek

Ứng dụng Windows nhẹ, sạch (C# WinForms, `.NET 8.0`) giúp chuyển nhanh độ phân giải màn hình theo các preset FPS (Valorant / CS2) mà không cần mở Windows Display Settings hay quyền Administrator.

## Tính năng

- **Không cần quyền Admin** (`asInvoker`), chạy trực tiếp qua Win32 Display APIs (`EnumDisplayDevices`, `EnumDisplaySettings`, `ChangeDisplaySettingsEx`).
- **Tự động nhận diện Max Hz:** Không hardcode tần số quét — mỗi độ phân giải luôn được chọn mức Hz cao nhất mà màn hình hỗ trợ.
- **Preset FPS có sẵn:**
  - **Chuẩn gốc:** `1920x1080`
  - **Valorant (True Stretched):** `1568x1080`, `1600x1080`, `1680x1050`
  - **CS2 (4:3 / 5:4):** `1280x960`, `1440x1080`, `1280x1024`
- **Tự ghim thêm (`+ Tự ghim thêm`):** Cho phép chọn và ghim thêm bất kỳ độ phân giải nào màn hình hỗ trợ (hữu ích cho màn 2K/4K), chuột phải để bỏ ghim. Lưu vào `config.json` cạnh file `WidePeek.exe`.
- **Tự động đóng app sau khi đổi:** Bật mặc định, lưu trong `config.json`.
- **Hỗ trợ nhiều màn hình:** Mặc định chọn màn hình chính (Primary).

## Lưu ý về độ phân giải tùy chỉnh

Các độ phân giải custom (như `1568x1080`) cần được tạo **một lần** trong **NVIDIA Control Panel** hoặc **AMD Adrenalin** trước. Nếu chưa tạo, nút preset sẽ bị làm mờ với ghi chú `"Chưa tạo trong NVIDIA/AMD"`.

## Build

Yêu cầu .NET 8 SDK trở lên:

```bat
dotnet build -c Release
```

Để đóng gói thành 1 file `WidePeek.exe` độc lập (không cần cài .NET):

```bat
publish.bat
```

hoặc chạy trực tiếp:

```bat
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish
```
