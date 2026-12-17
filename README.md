# AmeeTFT

AmeeTFT là ứng dụng Windows tiếng Việt giúp người chơi Đấu Trường Chân Lý tìm đội hình, so sánh biến thể, xếp bàn và ghim hướng dẫn trong trận.

**[Tải AmeeTFT 0.14.0 cho Windows x64](https://github.com/doubleD1302/AmeeTFT/releases/download/v0.14.0/AmeeTFT-Setup-0.14.0-win-x64.exe)** · [Ghi chú phát hành](https://github.com/doubleD1302/AmeeTFT/releases/tag/v0.14.0) · [Hướng dẫn sử dụng](HUONG_DAN.md) · [Kế hoạch](KE_HOACH_TFT_OVERLAY.md)

Bộ cài đã bao gồm .NET. Chọn lối tắt trên màn hình nền hoặc menu Start khi cài đặt. Nếu máy chưa có WebView2, hãy kết nối Internet để tải thành phần này từ Microsoft.

![Bảng hạng đội hình AmeeTFT](previews/0.12.0-tim-kiem/bang-hang.png)

## Huấn luyện và tổng kết trận 0.24.0

Sau khi TFT chuyển sang màn hình kết quả, **Huấn luyện → Tổng kết trận** tự mở. Chọn kỹ năng để xem điểm từng vòng, hướng xử lý và tiến bộ so với tối đa 5 ván trước cùng bản vá và chế độ. **Luyện lại vòng** đưa tình huống sang Phòng tập. **Đặt mục tiêu luyện** bật lời nhắc trong các ván sau.

Sáu kỹ năng gồm **Eco, Flex, Def máu, Tempo, Dùng đồ và Xây sân**. Flex cần 2 tình huống, các kỹ năng khác cần 3 vòng đủ dữ liệu. Từ 3 kỹ năng đã chấm, Amee tính điểm trung bình và tier S–D theo mốc luyện tập. **May mắn shop** được thống kê riêng. Có thể kiểm tra và sửa % máu đầu vòng trong báo cáo. Thứ hạng do người chơi nhập riêng. Amee lưu cục bộ tối đa 20 ván.

**Xem sổ từng vòng** để lọc theo giai đoạn và đối chiếu ví, lãi dự kiến, máu trước và sau giao tranh cùng các lần nâng sao trên sân. Vàng nhận và chi được cộng từ các lần ví tăng, giảm mà ứng dụng quan sát được. Một lần mua và bán giữa hai mẫu có thể bù trừ nhau. Bạn có thể nhập số đã kiểm chứng, đặt trần lãi khi nhận lõi và chấm lại. [Xem cách đọc sổ](HUONG_DAN.md#sổ-từng-vòng).

## Overlay

Bảng trước khi ghim giữ nguyên các thẻ khi điểm thay đổi, lọc các lần đọc hụt trong shop và đối chiếu tướng đã biết với thanh máu mới. Các vùng HUD dùng chung bộ nhận dạng chữ và tái sử dụng bộ đệm. Khi Windows thiếu bộ nhớ, ứng dụng tự giảm nhịp quét.

Danh mục có 361 lõi với hạng S–D. Thư viện và overlay dùng chung quy tắc chọn đội hình trong `App/www/augment-fit.js`. Hạng lấy từ bảng MetaTFT. AmeeTFT tự gợi ý bài dựa trên hiệu ứng lõi, tộc hệ, trang bị và lối chơi.

Đặt biến môi trường `AMEE_AUGMENT_AUDIT=1` khi chạy `--smoke` để thử nhận diện tên và biểu tượng thu phóng trên dữ liệu mô phỏng. Hai báo cáo `badges-open.tsv` và `badges-pinned.tsv` kiểm tra hạng và chân dung thực tế của từng nhãn.

Khi chưa ghim bài, [bảng gợi ý](HUONG_DAN.md) giữ các hướng đã đề xuất trong trận và cập nhật điểm khả thi theo sân, hàng chờ, lượt mua và shop. Điểm đo mức khớp với khung hiện tại và đội hình hoàn chỉnh. Rê vào thẻ để xem căn cứ, nhấn **Quân** để sửa sao hoặc báo đã bán và **Ưu tiên** để đến bài nổi bật.

Trong bảng **Cấp**, số màu vàng đánh dấu mốc hoàn thiện đội hình chính. Khi chọn nâng cấp, hạng và chân dung chủ lực nằm ở mép dưới từng thẻ. Ứng dụng giữ kết quả từng ô qua hai lần đọc hụt liên tiếp.

Rê chuột vào ô trang bị để xem công thức bằng hình ảnh. Nền bán trong suốt ôm sát hàng tướng. Trong trận thường, dùng **Alt + G** để [xem gợi ý đi chợ](HUONG_DAN.md#đi-chợ) theo đội hình đã ghim. Bảng ưu tiên mảnh còn thiếu dựa trên kho vừa đọc được. Chọn một mảnh để lọc thủ công.

AmeeTFT dùng tướng đã ghi nhận, cấp, sao, mốc tộc hệ và trang bị để gợi ý vị trí. Bấm **Đồ** để xem kho và từng nhóm trang bị dưới thanh máu xanh. Tên suy từ lượt mua có dấu **?**. Trỏ vào thanh máu và nhấn **Alt + D** để gán hoặc sửa tên. Nếu đã bán hết một tướng, bấm chuột phải vào chân dung trên sơ đồ gợi ý để loại tướng đó. Xem [cách chỉnh tiến độ](HUONG_DAN.md#tiến-độ-trong-trận).

## Phòng tập 0.14.0

**Huấn luyện** có năm chặng từ đọc khởi đầu đến xoay bài, kèm so lõi, bàn xếp tướng, công thức đồ và ngân sách. Dùng **Ảnh và video** để ghi lại nhiều mốc, rồi vào **Hồ sơ** để thử quyết định khác và ôn kỹ năng. Xem [cách luyện tập](HUONG_DAN.md#huấn-luyện).

Mục tiêu luyện tập giới hạn ở S, A, B. Bộ lọc xét điều kiện từng biến thể, ưu tiên hạng cao trong các phương án phù hợp và giữ thư viện tra cứu đầy đủ. Xem `App/www/training.js` cho quy tắc, `App/www/studio.js` cho giao diện và `Tests/training.mjs` cho kiểm thử. Tính năng dùng dữ liệu trên máy và tình huống luyện tập, không tự phân tích trận đang chơi.

## Đồng bộ

Cửa sổ phóng to vừa vùng làm việc Windows, chừa thanh tác vụ. Trong **Thiết lập**, hai công tắc cho phép tự cập nhật giáo án và ứng dụng khi mở hoặc sau mỗi 3 giờ. Nút **Đồng bộ ngay** kiểm tra cả hai. Người đang dùng 0.12.0 cần cài bản mới một lần.

- [GitHub Actions](https://github.com/doubleD1302/AmeeTFT/actions/workflows/catalog.yml) chạy theo lịch 3 giờ, kiểm tra dữ liệu rồi xuất bản trên [nhánh catalog](https://github.com/doubleD1302/AmeeTFT/tree/catalog). Ứng dụng so khớp SHA-256, bản vá, phiên bản dữ liệu, tài nguyên và thời điểm trước khi thay bộ đệm. Khi nguồn bị lỗi, máy vẫn dùng giáo án đã có.
- Bản cài Windows tải bộ cài x64 từ GitHub Releases, kiểm tra phiên bản và SHA-256 rồi cài khi người dùng đóng ứng dụng ngoài trận. Bản chạy trực tiếp cần bấm cài trong Thiết lập. Khi phát hành, dùng thẻ `vX.Y.Z` và tệp `AmeeTFT-Setup-X.Y.Z-win-x64.exe`. Chạy `dotnet run --project Tests/Updates` để kiểm tra trình cập nhật.

## Cấu trúc

- `App/Program.cs` khởi tạo WPF, WebView2, SQLite và Windows OCR. Trang nội bộ chỉ được nạp từ thư mục www. Bộ nhớ cá nhân và dữ liệu cấp ứng dụng được tách riêng.
- `App/MatchPresence.cs` đọc mốc phiên, chế độ, lượt mua và nâng sao từ TFT.log. `App/ItemVision.cs` đối chiếu ảnh trang bị trên HUD với biểu tượng cục bộ. `App/www/data/tockers.json` chứa gợi ý PvE dùng chung cho giao diện và overlay. `App/OverlayPanel.cs` dựng thẻ tướng, sao, đồ và bóng đèn.
- `App/OverlayManager.cs` tạo cửa sổ nổi, điều khiển phím tắt, vị trí, khóa chuột và ba nhãn nâng cấp.
- `App/LevelReader.cs` đọc cấp bằng Windows OCR. `App/OverlayLevel.cs` kiểm tra tín hiệu qua nhiều lần đọc và cập nhật bảng ghim.
- `tools/flex.py` chuẩn hóa biến thể tướng và trang bị. `App/www/flex.js` chọn cặp thay thế theo đội hình từng cấp.
- `App/OverlaySelector.cs` hiển thị các bài trong trận. `App/www/roadmap.js` dựng lộ trình từng bài từ 2-1. `tools/ratings.py` phân hạng tướng và trang bị theo nhóm.
- `App/www` chứa giao diện tiếng Việt, bộ phân loại câu hỏi, luật dựng đội hình và danh mục ngoại tuyến. `data/catalog.json` là bộ dữ liệu đã chuẩn hóa. SQLite lưu bản nháp, bài đã lưu, nhật ký và thiết lập trên từng máy.
- `App/www/positions.js` đặt nhạc cụ Beach Pop theo mốc 3 và 5. Sáu ảnh `img/beach-*.webp` dùng ngoại tuyến lấy từ [bảng nhạc cụ TFTClimb](https://www.tftclimb.com/en/cheatsheet/tft-beach-pop-instruments). Tên tiếng Việt đối chiếu với dữ liệu mùa 19. Lựa chọn của người dùng được lưu riêng với các ô tướng.
- `tools` nhập dữ liệu và đóng gói. `Tests` kiểm tra danh mục, cơ chế coaching, mã đội và luồng người dùng.

## Xây dựng và kiểm thử

Dùng PowerShell tại thư mục dự án. Cần .NET 10 SDK, WebView2, Node.js 24, Chrome. Chỉ cần Python 3.10+ và requests nếu muốn cập nhật danh mục. Đóng bản đang chạy trước khi xuất lại.

```powershell
npm.cmd ci --ignore-scripts
npm.cmd test
.\tools\build.ps1
```

Lệnh build chạy lại kiểm thử rồi xuất bản Windows x64 phụ thuộc .NET Desktop Runtime vào Release. Kiểm thử cuối dùng chính tệp phát hành với hồ sơ tạm ở .cache/check, kiểm tra khởi động, SQLite, cờ nhấp xuyên chuột, dựng nhãn và thử OCR trên ảnh chữ tổng hợp. Kết quả OCR nằm trong ok.txt. Chạy thử trực tiếp trên máy chơi vẫn cần thiết để kiểm tra DPI, phím trùng, cửa sổ game và mức giảm FPS.

## Đóng gói bộ cài Windows

Chạy `.\tools\installer.ps1` bằng PowerShell với Inno Setup 6.4 trở lên. Nếu ISCC.exe nằm ngoài PATH và thư mục cài mặc định, truyền đường dẫn bằng `-Compiler`. Script chạy kiểm thử, xuất bản win-x64 kèm .NET và đóng gói tệp cài đặt vào Release. Lần đầu cần Internet để tải trình cài WebView2 của Microsoft. Script kiểm tra chữ ký trước khi đóng gói.

Trình cài chỉ ghi vào tài khoản Windows hiện tại. AppId cố định giúp cập nhật bản cũ. Chương trình và lối tắt được gỡ qua Windows, hồ sơ người dùng nằm riêng. Xem [cách Microsoft phân phối WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution).

## Dữ liệu

Bản phát hành kèm dữ liệu 19.2. Không cần tải lại để dùng. Khi được phép làm mới từ nguồn công khai cùng bản vá, chạy `python tools/refresh.py` rồi `.\tools\build.ps1`. Cơ chế này mở trang công khai trong phiên Chrome trống, duyệt lần lượt các bài hiển thị và chỉ lấy phản hồi dữ liệu thuộc danh mục cho phép. Không cung cấp cookie hoặc thông tin đăng nhập. Nếu nguồn đổi cấu trúc hoặc hạn chế lượt truy cập, dừng và giữ bản đã kiểm chứng.

Dùng `python tools/refresh.py --offline` để dựng lại từ các tệp đệm có sẵn trên máy phát triển. Bộ nhập hiện giới hạn ở mùa 19, có đối chiếu phiên bản và khóa ID. Khi đổi bản vá cần đối chiếu lại phiên bản Riot, bộ lọc, mô tả, các quy tắc và ví dụ mã đội trước khi cập nhật. Quyền xuất bản lại dữ liệu chưa được xác minh.

## Kiểm tra thủ công khi chơi

1. Ghim một bài và vào trận để kiểm tra thanh tướng tự mở. Bấm **Sơ đồ** để mở vị trí tướng và **Tất cả đội hình** để quay về thư viện AmeeTFT. Kiểm tra nút mở thư viện khi chưa ghim. Thử di chuyển bảng, nhấp xuyên, khóa và mở khóa.
2. Vào một trận Gà Máy, kiểm tra nhãn GÀ MÁY, bóng đèn PvE và việc đặt lại khi sang trận thường. Bật ba nhãn. Thử đổi riêng ô giữa, đóng tra cứu, đổi vòng và xác minh không còn tên cũ. Thử ở DPI 100%, 125%, 150%.
3. Sao chép Mã Đội, dán vào công cụ của TFT, xác nhận đúng tướng và kiểm tra nhắc trong shop.
4. Thử Alt+Tab, đổi độ phân giải, giọng đọc và phiên ngoại tuyến. Đo FPS cùng điều kiện khi bật và tắt overlay.
5. Đối chiếu OCR trên ảnh trận đã kết thúc. Độ chính xác trên ảnh tổng hợp chưa đại diện cho ảnh game.
