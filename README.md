# SmartAI — App điện thoại cho SmartHome AI (iOS + Android)

App SmartAI (.NET MAUI) điều khiển nhà thông minh SmartHome AI: đăng nhập bằng **IP / DDNS máy chủ** hoặc **tài khoản SmartAI** (số điện thoại / email).

- Phần mềm máy chủ & Client Windows: https://github.com/nguyenbanhu196/SmartHomeAI/releases
- App Android: https://github.com/nguyenbanhu196/SmartAI/releases

## Tải app

Vào **[Releases](../../releases)**:

| File | Dùng cho |
|---|---|
| `SmartAI_v1.1.0.ipa` | iPhone / iPad |
| `SmartAI_v1.1.0.apk` | Android |
| `SmartAI_v1.1.0.zip` | Cả 2 app trong 1 file |

## Build bằng GitHub Actions (không cần máy Mac)

1. Tab **Actions** → **Build SmartAI (iOS + Android)** → **Run workflow** (để tích "Đăng lên GitHub Releases").
2. Khoảng 15–25 phút: máy Mac của GitHub build `.ipa`, máy Linux build `.apk`, rồi đóng gói `.zip` chứa cả 2 app và đăng lên Releases.
3. Mỗi lần push lên nhánh `main` workflow cũng tự chạy (file tải ở mục **Artifacts** của lần chạy).

## Cài .ipa lên iPhone

**Chưa có tài khoản Apple Developer** (mặc định — file .ipa chưa ký):
- Cài bằng [Sideloadly](https://sideloadly.io) hoặc [AltStore](https://altstore.io) trên máy tính, đăng nhập Apple ID miễn phí → công cụ tự ký và cài app.
- Với Apple ID miễn phí, app chạy được 7 ngày rồi cần cài lại (giới hạn của Apple).

**Có tài khoản Apple Developer** (99 USD/năm) — để Actions xuất .ipa đã ký sẵn, thêm 3 Secrets trong **Settings → Secrets and variables → Actions**:

| Secret | Nội dung |
|---|---|
| `IOS_P12_BASE64` | Chứng chỉ ký (Apple Distribution / Development) xuất từ Keychain thành `.p12`, mã hoá base64 |
| `IOS_P12_PASSWORD` | Mật khẩu của file `.p12` |
| `IOS_PROFILE_BASE64` | Provisioning profile `.mobileprovision` của App ID `com.smarthomeai.smartai`, mã hoá base64 |

Mã hoá base64 trên Windows (PowerShell): `[Convert]::ToBase64String([IO.File]::ReadAllBytes("cert.p12")) | Set-Clipboard`

## Cài .apk lên Android

Chép file vào điện thoại → mở → cho phép "Cài ứng dụng từ nguồn không xác định".

## Kết nối

- **Máy chủ:** IP / DDNS của SmartAI Server, cổng **5090** (hoặc **8443** khi bật HTTPS — cần HTTPS để dùng micro cho Học tiếng Anh).
- **Tài khoản SmartAI:** cần dịch vụ SmartAI Cloud; nhập địa chỉ Cloud ở biểu tượng ⚙ trên màn hình đăng nhập.
