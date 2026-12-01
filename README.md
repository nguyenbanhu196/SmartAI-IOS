# SmartAI — App iPhone / iPad cho SmartHome AI

App SmartAI (.NET MAUI) điều khiển nhà thông minh SmartHome AI: đăng nhập bằng **IP máy chủ** hoặc **tài khoản SmartAI** (số điện thoại / email).

- Phần mềm máy chủ & Client Windows: https://github.com/nguyenbanhu196/SmartHomeAI/releases
- App Android: https://github.com/nguyenbanhu196/SmartAI/releases

## Tải app

Vào **[Releases](../../releases)**:

| File | Dùng cho |
|---|---|
| `SmartAI_v1.2.4.ipa` | iPhone / iPad |
| `SmartAI_v1.2.4.zip` | File `.ipa` + hướng dẫn cài (README) |

## Build bằng GitHub Actions (không cần máy Mac)

1. Mỗi lần push lên nhánh `main` workflow **tự chạy** (hoặc tab **Actions** → **Build SmartAI iOS** → **Run workflow**).
2. Khoảng 15–25 phút: máy Mac của GitHub build `.ipa`, đóng gói `SmartAI_v1.2.4.zip` và đăng lên Releases (tag `v1.2.4`).
3. File cũng có ở mục **Artifacts** của lần chạy.

Phát hành bản mới: tăng `APP_VERSION` trong `.github/workflows/build.yml`, `ApplicationDisplayVersion` + `ApplicationVersion`
trong `SmartAI/SmartAI.csproj` và `MauiProgram.AppVersion` trong `SmartAI/App.cs`.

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

## Đăng nhập

- **Bằng IP máy chủ:** Tài khoản, Mật khẩu, IP máy chủ, Port (mặc định **6060** — cổng Application Server) → **Đăng nhập**. App tự nhận máy chủ dùng HTTP hay HTTPS
  (micro Học tiếng Anh / Trợ lý AI dùng micro gốc của iPhone, không cần HTTPS).
- **Bằng số điện thoại / email:** bấm **Đăng ký**, nhập số điện thoại (hoặc email) + mật khẩu → dùng ngay. Không cần SmartAI Cloud,
  không mã đồ hoạ / OTP — tài khoản lưu trên chính điện thoại (mật khẩu mã hoá một chiều), giống SuperVMS.
  Muốn tài khoản dùng chung nhiều điện thoại + OTP: chạy SmartAI Cloud và đặt biến
  **Settings → Secrets and variables → Actions → Variables → `SMARTAI_CLOUD_URL`** (vd. `https://cloud.ten-mien-cua-ban.vn`) rồi chạy lại Actions.
  Đăng nhập xong vào giao diện **SmartAI Home**: thêm nhà (IP trong nhà + IP Public/DDNS + cổng NAT + tài khoản SmartHome Server) một lần,
  app tự chọn địa chỉ kết nối được (ở nhà hoặc 4G). Thiết bị, phòng, năng lượng điện mặt trời, pin lưu trữ, Trợ lý AI.

## Cập nhật phiên bản

App kiểm tra bản mới ở Releases của repo này (tự động 1 lần/ngày, hoặc **Kiểm tra cập nhật** ở màn hình đăng nhập / menu ⇄).
iOS không cho app tự cài, nên app mở trang Releases để tải `.ipa` mới và cài lại bằng Sideloadly / AltStore.
