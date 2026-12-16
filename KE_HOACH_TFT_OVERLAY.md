# Kế hoạch xây dựng ứng dụng trợ lý đội hình TFT

**Bản đề xuất ngày 16/12/2026** · Windows 11 x64 · Tiếng Việt · Ưu tiên TFT xếp hạng trên PC, chế độ cửa sổ không viền.

Mục tiêu là giúp người chơi xây đội hình, tra cứu nâng cấp phù hợp với từng bài, đánh dấu tướng trong cửa hàng, xem lời nhắc và luyện tập cùng AI chuyên TFT trước và sau trận.

**Tiến độ 16/12/2026.** Đã có [bản Windows 0.1](Release/TftDesk.exe) và [hướng dẫn sử dụng](HUONG_DAN.md). Các mục dưới đây là thiết kế đích. Bản đầu có dữ liệu 19.2, bộ dựng bài, Mã Đội, bảng ghim, nhãn nâng cấp thủ công, phân loại câu hỏi ngoại tuyến, OCR chữ từ ảnh hoặc khung video và nhật ký. Liên kết bài với lõi do ứng dụng tổng hợp, chưa có liên kết trực tiếp trong phản hồi MetaTFT. Chưa có mô hình ngôn ngữ sinh văn bản, nhận diện toàn bộ bàn cờ, tự cập nhật xuyên bản vá hay kiểm thử trong trận thật.

## 1. Người chơi sẽ sử dụng thế nào?

| Thời điểm | Người chơi thao tác | Ứng dụng hiển thị |
|---|---|---|
| Trước trận | Gõ tên tướng có dấu hoặc không dấu, lọc theo tộc hệ, lối chơi, bậc xếp hạng và khu vực nếu có dữ liệu | Danh sách đội hình theo phiên bản, tướng chủ lực, chống chịu, số trận và thống kê có nguồn |
| Xem giáo án | Mở một đội hình, chọn biến thể | Bàn cờ mẫu đầu, giữa và cuối trận, trang bị ưu tiên và thay thế, mốc lên cấp hoặc roll tham khảo, lõi và ghi chú |
| Tra nâng cấp | Mở **Tier list nâng cấp** hoặc thẻ **Lõi phù hợp** trong giáo án | Xếp hạng theo vòng, độ hiếm, danh sách bài phù hợp, điều kiện và nguồn của từng gợi ý |
| Luyện tập với AI | Trước trận, chọn hai lối chơi hoặc ba nâng cấp để so sánh. Sau trận, chọn mốc muốn xem lại | Giải thích bằng tiếng Việt, dẫn nguồn, so sánh đánh đổi và đề xuất bài tập cá nhân |
| Tự xây bài | Sao chép giáo án hoặc tạo mới, kéo thả tướng trên bàn 4 × 7, gắn đồ, lưu từng giai đoạn | Bản nháp riêng với vị trí, số sao mục tiêu, tộc hệ và tên do người chơi đặt. Giữ nguyên bài gốc |
| Vào trận | Chọn **Sao chép Mã Đội**, dán vào **Chuẩn Bị Đội Hình** trong TFT, bật **Nhắc nhở** rồi ghim giáo án | TFT đánh dấu tướng trong cửa hàng. Overlay hiện tướng mục tiêu, sơ đồ, đồ và tên biến thể |
| Trong trận | Tự chuyển thẻ giai đoạn, xem lời nhắc hoặc chỉnh bản nháp thủ công | Các lựa chọn đã soạn trước cùng lợi ích và rủi ro. Bản nháp tách riêng và không làm thay đổi lời khuyên |
| Mở màn hình chọn nâng cấp | Bật **Overlay nâng cấp** và gán lõi cho từng vị trí trái, giữa, phải | Ba nhãn độc lập nằm sát mép trên của từng thẻ trong game. Mỗi nhãn hiện tên, hạng theo vòng và liên kết với bài đã ghim |
| Sau trận | Mở **Xem lại trận**, chọn ảnh hoặc bản ghi trận đã kết thúc, xác nhận thông tin nhận diện | Các quyết định đáng xem lại theo từng mốc, phương án khác và một mục tiêu luyện tập cho trận sau |

**Ví dụ cần thử ngay trong bản mẫu.** Chuẩn bị một bài Fast 8 với hai phương án cấp 8 và 9. Ghim phương án cấp 8, mở thẻ trang bị, đổi sang cấp 9, kéo một tướng sang góc đối diện trong bản nháp rồi khóa bảng. Khi mở lại, bản nháp giữ vị trí mới và giáo án gốc vẫn giữ vị trí cũ.

### Điều khiển overlay đề xuất

- **Alt + Q** ẩn hoặc hiện. **Alt + W** chuyển giữa chế độ xem xuyên chuột và tương tác. **Alt + E** chuyển thẻ giai đoạn. Cho phép đổi phím nếu trùng.
- Mặc định khóa tương tác. Khi khóa, cú nhấp đi xuyên qua bảng và cửa sổ không lấy tiêu điểm. Khi mở khóa, hiện viền rõ ràng, cho phép kéo, thu phóng và sửa bản nháp. Có nút khóa lại và cách khôi phục từ khay hệ thống.
- Bảng thu gọn chỉ hiện chủ lực và trang bị. Bảng mở rộng có sơ đồ và ghi chú. Ghi nhớ vị trí theo màn hình, cho phép chỉnh độ trong suốt. Tránh che cửa hàng, hàng chờ, máu và vàng. Thử chế độ cửa sổ không viền trước, chưa cam kết hỗ trợ toàn màn hình độc quyền.

### 1.1. Đánh dấu tướng trong cửa hàng

1. Trong từng biến thể, chọn tướng chủ lực, chống chịu và tướng giữ đồ tạm thời. Lưu danh sách riêng cho từng giai đoạn để tránh đánh dấu quá nhiều tướng cùng lúc.
2. Hiện tên, chân dung, giá và vai trò để người chơi kiểm tra trước khi sao chép. Ưu tiên liên kết Mã Đội do người chơi xuất từ TFT với đúng mùa và danh sách tướng. Chỉ tự tạo mã sau khi kiểm chứng định dạng và thử nhập lại trên phiên bản hiện hành.
3. Người chơi [dán Mã Đội vào Chuẩn Bị Đội Hình](https://teamfighttactics.leagueoflegends.com/vi-vn/news/game-updates/teamfight-tactics-patch-14-22-notes/) và [bật Nhắc nhở để TFT đánh dấu tướng trong cửa hàng](https://teamfighttactics.leagueoflegends.com/vi-vn/news/game-updates/teamfight-tactics-patch-13-20-notes/). Ứng dụng chỉ sao chép khi người chơi bấm nút. TFT hiển thị dấu trong shop.
4. Nếu chỉnh danh sách, đổi mùa hoặc mã lỗi, vô hiệu hóa mã cũ và hiện cách chọn tướng thủ công. Đổi thẻ overlay không tự đổi đội hình đã chọn trong TFT. Khi đổi phương án, người chơi tự chọn đội đã lưu hoặc dán mã mới.

### 1.2. Hướng dẫn cách chơi và lời nhắc

Mỗi giáo án giải thích điều kiện thuận lợi, cách giữ máu và kinh tế, mốc lên cấp, mục tiêu roll, phương án thay thế và chi phí của từng lựa chọn. Người chơi chọn bài và mục tiêu luyện tập trước trận. Ví dụ nội dung để biên soạn theo từng bản vá:

| Lối chơi | Hai phương án để so sánh | Câu hỏi tự kiểm tra |
|---|---|---|
| Reroll | Roll chậm để giữ lợi tức hoặc chi nhiều vàng hơn để củng cố bàn | Mốc dừng roll và phương án khi thiếu bản sao là gì? |
| Tiêu chuẩn | Giữ tướng cầm đồ tạm hoặc chuyển sang chủ lực mới | Sau khi chuyển đồ, tuyến trước và nguồn sát thương còn đủ không? |
| Fast 8 | Tích vàng lên cấp 8 hoặc củng cố đội hình ở cấp 7 | Phần vàng dành cho nâng cấp và phần dành để tìm tướng khác nhau thế nào? |

- Soạn thẻ theo các mốc như **2-1**, **3-2**, **4-1**. Mỗi thẻ có tối đa ba việc cần nhớ, ví dụ kiểm tra trang bị nằm chờ, xem lại tuyến trước và cân nhắc ngân sách lên cấp. Cho phép tự viết lời nhắc trước trận.
- **Alt + R** mở hoặc ẩn danh sách nhắc. Chuyển thẻ bằng tay, đánh dấu đã xem, tùy chọn đọc tiếng Việt khi mở thẻ và tắt tiếng nhanh. Chỉ phát một lần cho mỗi lần người chơi chủ động yêu cầu. Không bật theo thời gian suy đoán, vòng đấu, vàng, máu hay cửa hàng.
- Khi người chơi đổi phương án, hiển thị nội dung đã chuẩn bị cho phương án đó. Không dùng thao tác đánh dấu, bản nháp hay thông tin nhập tay làm tín hiệu để đưa lệnh mua, bán, roll hoặc chuyển bài trong trận.

### 1.3. Đọc ảnh màn hình và coaching sau trận

**Đầu vào.** Ở mục Xem lại trận, người chơi chọn ảnh chụp hoặc video đã lưu của trận đã kết thúc. Bắt đầu với ảnh đơn, sau đó hỗ trợ chọn nhiều mốc trên video. Nếu có lịch sử đấu từ Riot, dùng kết quả để đối chiếu đội hình cuối cùng. Chỉ riêng kết quả cuối trận không đủ để suy ra diễn biến từng vòng.

**Nhận diện.** Đọc chữ và số trên ảnh (OCR) cho vòng, máu, vàng, cấp và kinh nghiệm. Đối chiếu chân dung và biểu tượng với danh mục đúng mùa để thử nhận diện tướng trên sân, hàng chờ, trang bị và các ô shop của người chơi. Đánh dấu vùng không chắc chắn để người chơi sửa hoặc bỏ qua. Không suy diễn ô bị che hay ghép các mốc không rõ thứ tự.

**Bài học.** Mỗi nhận xét dẫn tới ảnh hoặc thời điểm trong video, nêu dữ kiện đã xác nhận, giải thích hai phương án và đề xuất một bài tập. Có thể tô viền tướng trùng danh sách mục tiêu trên ảnh shop khi xem lại. Chỉ kết luận đã bỏ qua tướng nếu các khung hình tiếp theo đủ rõ. Không chấm điểm quyết định dựa riêng vào thứ hạng cuối trận.

**Ví dụ.** Ảnh ở 4-1 cho thấy một tướng mục tiêu trong shop. Ứng dụng khoanh ô tướng trên ảnh và giải thích tác động của hai lựa chọn mua để giữ cặp hoặc giữ vàng cho cấp tiếp theo. Nếu chưa xác nhận có cặp, chỉ mô tả đây là điều kiện giả định. Bài tập trận sau là đặt trước ngân sách roll và tự đánh giá lại sau trận.

**Quyền riêng tư.** Mặc định xử lý cục bộ, chỉ đọc tệp đã chọn, bỏ qua chat và tên tài khoản, không tự quay màn hình hay gửi ảnh ra ngoài. Chỉ lưu dữ kiện và ghi chú khi người chơi chọn lưu. Cho phép xóa buổi phân tích và tệp tạm mà không xóa bản ghi gốc.

### 1.4. Tier list nâng cấp và tra cứu hai chiều

**Bảng xếp hạng.** Cho phép chuyển giữa dạng lưới theo hạng và dạng bảng tìm kiếm. Lọc theo mùa, phiên bản, vòng xuất hiện (ví dụ 2-1, 3-2, 4-2), độ hiếm (Bạc, Vàng, Kim Cương) và nhóm tác dụng như kinh tế, giao tranh, trang bị hoặc tộc hệ. Tìm bằng tên Việt, tên Anh hoặc tiếng Việt không dấu. Từng thẻ hiển thị biểu tượng, mô tả, hạng theo nguồn, vòng, ngày cập nhật và số bài có liên kết.

| Điểm bắt đầu | Kết quả | Thao tác tiếp theo |
|---|---|---|
| Chọn một đội hình | Các lõi được gợi ý cho đúng bài và biến thể, phân theo vòng nếu nguồn có. Giữ thứ tự của nguồn khi có ý nghĩa | Mở lý do phù hợp, điều kiện cần, lợi ích và điểm yếu. Ghim danh sách vào giáo án |
| Chọn một nâng cấp | Tất cả bài đã đồng bộ có gợi ý lõi này, kèm biến thể, chủ lực và lối chơi | Mở bài, xem lựa chọn thay thế hoặc lưu vào thư viện cá nhân |
| Chọn tối đa ba lõi để luyện tập trước trận | So sánh tác dụng, hạng chung, bài liên quan, điều kiện kích hoạt và rủi ro | Hỏi AI vì sao một lõi hợp bài hơn và lưu bản so sánh trước trận |

**Cách đọc kết quả**

- **Độ hiếm** là thuộc tính trong game. **Hạng chung** là đánh giá của nguồn theo vòng. **Phù hợp với bài** là quan hệ giữa lõi và đội hình cụ thể. Không tự suy từ hạng S rằng lõi phù hợp với mọi bài.
- [MetaTFT Augments](https://www.metatft.com/augments) giới thiệu tier list do chuyên gia duy trì. [MetaTFT](https://www.metatft.com/) mô tả phần gợi ý nâng cấp khi mở chi tiết từng đội hình. Đối chiếu dữ liệu thực tế của từng mùa trước khi nhập. Không biến hạng chuyên gia thành tỷ lệ thắng hay điểm phần trăm.
- Gắn nhãn riêng **MetaTFT gợi ý**, **Giáo án tự soạn** và **AI phân tích**. Danh sách theo chiều lõi → bài được tạo bằng cách đọc ngược các liên kết bài → lõi đã xác minh. AI chỉ bổ sung giải thích hoặc giả thuyết có điều kiện ở phần riêng, không tự sửa danh sách nguồn.
- Nếu thiếu hạng, ghi **Chưa xếp hạng**. Nếu chưa thấy liên kết, ghi **Chưa có gợi ý cho bài này**. Không gán hạng thấp hoặc kết luận khắc chế. Nếu nguồn chỉ áp dụng cho cả bài, ghi **Chung cho đội hình** thay vì gán riêng cho từng biến thể hay từng vòng.

#### Overlay ngay trên từng thẻ nâng cấp

**Yêu cầu giao diện.** Khi bật chế độ này, mỗi thẻ nâng cấp có một nhãn riêng căn giữa theo mép trên của thẻ tương ứng. Giữ nguyên thứ tự trái, giữa, phải kể cả khi hạng khác nhau. Nhãn nằm trong vùng trống, không che tên, mô tả, nút đổi hay vùng chọn của game. Nếu thiếu chỗ, thu gọn nhãn và đưa phần giải thích ra cạnh màn hình.

Minh họa bằng dữ liệu giả định với một bài đã ghim và vòng 3-2 do người chơi chọn:

| Trên thẻ trái | Trên thẻ giữa | Trên thẻ phải |
|---|---|---|
| **A · Lõi 1** | **S · Lõi 2** | **Chưa xếp hạng · Lõi 3** |
| Có trong bài ghim | Chưa có liên kết | Có trong bài ghim |
| Kinh tế · 3-2 | Giao tranh · 3-2 | Trang bị · 3-2 |

- **Hiển thị.** Dùng cả chữ và màu để phân biệt hạng. Nhãn “Có trong bài ghim” chỉ xuất hiện khi dữ liệu đã lưu liên kết đúng lõi với bài hoặc biến thể đang ghim. Nếu chưa ghim bài, hiện nhóm tác dụng và ẩn dòng liên kết. Mở chi tiết bằng phím để xem nguồn, bản vá, bài liên quan và giải thích đã chuẩn bị. Không xếp lại ba ô hoặc tô nổi một ô như lệnh chọn.
- **Thao tác bản đầu.** Dùng **Alt + A** để bật hoặc đóng cả ba nhãn. Chọn vòng bằng tay. **Alt + 1 / 2 / 3** mở ô tra cứu tương ứng ở cạnh màn hình. Gõ một phần tên không dấu và xác nhận bằng biểu tượng, tên và hậu tố + hoặc ++. Bảng tra cứu đóng ngay khi xác nhận. Các nhãn luôn cho phép nhấp xuyên qua, kể cả lúc bảng tra cứu mở. Phím tắt có thể đổi và chỉ điều khiển ứng dụng.
- **Đổi riêng một lõi.** Người chơi mở lại ô tương ứng để xóa ngay thông tin cũ và gán lõi mới. Hai ô còn lại giữ nguyên. Nếu hủy tra cứu, ô vừa xóa để trống. Vì bản đầu không nhận biết thao tác đổi bên trong game, người chơi phải cập nhật ô này thủ công. Khi đóng hoặc đổi vòng, xóa cả ba liên kết vị trí. Ẩn tất cả nhãn khi chuyển sang cửa sổ khác.
- **Căn chỉnh.** Lưu ba điểm neo theo tỷ lệ kích thước vùng hiển thị game trên từng màn hình. Cho phép căn chỉnh bằng bản xem thử. Khi đổi kích thước, DPI hoặc màn hình, tính lại vị trí. Nếu chưa căn được, ẩn nhãn và hiện tùy chọn căn lại để tránh gắn sai thẻ.
- **Tự động nhận diện.** Mong muốn dài hạn là tự gắn nhãn đúng ô khi mở màn hình nâng cấp và khi đổi riêng một lõi. Chưa xác nhận có nguồn sự kiện được phép cho cách dùng này. [Tài liệu Overwolf về TFT](https://dev.overwolf.com/ow-native/live-game-data-gep/supported-games/teamfight-tactics/#augments) cảnh báo không dùng dữ liệu sự kiện nâng cấp của họ để hiển thị. Bản đầu chỉ dùng tra cứu thủ công từ dữ liệu tĩnh. Đưa mẫu ba nhãn vào hồ sơ gửi Riot xem xét, tách riêng yêu cầu tự động nhận diện. Không dùng OCR trực tiếp hoặc AI để tự chọn lõi.

### 1.5. AI coaching chuyên TFT

**Trước trận**, người chơi có thể hỏi “Vì sao một lõi cho lượt đổi miễn phí lại có giá trị khác nhau giữa reroll và Fast 8?”. AI tra mô tả lõi đúng phiên bản và giáo án tương ứng, sau đó giải thích thời điểm tận dụng lượt đổi, cấp độ tìm chủ lực và chi phí cơ hội so với tích vàng. Nếu chưa biết tên lõi hoặc điều kiện cụ thể, AI chỉ giải thích nguyên tắc chung.

**Trong trận**, overlay cho xem bài đã ghim, tier list và phần so sánh đã có trước trận. Người chơi tự mở thẻ. Không nhận diện ba lõi vừa xuất hiện để chọn thay người chơi, không gửi trạng thái trận đang chơi cho AI và không tự đổi thứ tự gợi ý.

**Sau trận**, người chơi chọn một mốc trong bản ghi hoặc ảnh đã lưu. Ngoài chỉ số và đội hình ở mục 1.3, nhận diện tên lõi đã chọn và các lựa chọn khác nếu chúng hiện rõ. Xác nhận từng lõi trước khi phân tích. Khi chỉ biết lõi đã lấy, AI phân tích cách tận dụng lõi đó, không khẳng định người chơi đã bỏ qua lựa chọn tốt hơn.

| Chuyên đề | Dữ kiện cần có | Nội dung coaching |
|---|---|---|
| Nâng cấp và chuyển bài | Mô tả lõi, vòng, biến thể và các liên kết đã xác minh | So sánh lợi ích ngắn hạn với giá trị cuối trận, nêu điều kiện để phương án khác hữu ích |
| Kinh tế và nhịp lên cấp | Vàng, cấp, máu và các mốc có thứ tự | So sánh phương án giữ lợi tức với chi vàng củng cố đội. Chỉ tính lượng vàng đã chi khi đủ dữ kiện |
| Roll và xây đội hình | Mốc roll, tướng, số sao, hàng chờ, đội hình mục tiêu | Xem lại ngân sách roll, tướng thay thế, thời điểm chuyển chủ lực và điều kiện dừng |
| Trang bị và xếp cờ | Trang bị, vị trí và vai trò tướng trong ảnh | Phân tích phân bổ đồ và cách bảo vệ chủ lực. Nêu giới hạn khi thiếu góc nhìn giao tranh |

**Kết quả mỗi buổi.** Chọn tối đa ba quyết định đáng xem lại. Mỗi nhận xét nêu điều quan sát được, dẫn tới ảnh hoặc mốc video và tài liệu đúng phiên bản, so sánh các phương án rồi chốt một bài tập đo được. Ví dụ, trong ba trận tiếp theo người chơi tự ghi ngân sách trước khi roll và so sánh với mức thực chi sau trận. Chỉ tổng hợp tiến bộ từ các buổi đã lưu, ghi rõ số trận có đủ dữ liệu và cho phép xóa lịch sử.

## 2. Thu thập và kết hợp dữ liệu

Mục tiêu là lấy đủ các đội hình và biến thể thuộc bộ lọc đã chọn trên [MetaTFT Comps](https://www.metatft.com/comps), cùng dữ liệu TFT liên quan để dựng giáo án. Đợt đầu ưu tiên bản vá hiện tại, xếp hạng, mọi khu vực và một nhóm rank xác định. Ghi đúng bộ lọc mà nguồn hỗ trợ. Sau khi đối soát mới mở rộng sang nhóm rank, khu vực và phiên bản khác.

| Nguồn | Dữ liệu cần lấy | Cách kiểm tra |
|---|---|---|
| [Riot Data Dragon](https://developer.riotgames.com/docs/tft#data-dragon) | ID, tên tiếng Việt, giá, biểu tượng tướng, tộc hệ, trang bị, lõi và mô tả có sẵn | Kiểm tra từng tệp của đúng mùa và bản vá. Nếu thiếu bản dịch thì dùng tên tiếng Anh và ghi nhận phần thiếu |
| [MetaTFT](https://www.metatft.com/) | Tên bài, tier, danh sách tướng, biến thể, vị trí, trang bị, tiến trình, số trận, hạng trung bình, tần suất chọn, Top 4 và Top 1, tùy dữ liệu được cung cấp | Xác minh quyền truy cập, lưu trữ, hiển thị lại, giới hạn truy vấn, phân trang và định nghĩa chỉ số. Đối chiếu cùng bộ lọc và thời điểm |
| [MetaTFT Augments](https://www.metatft.com/augments) và [chi tiết Comps](https://www.metatft.com/comps) | Hạng của lõi theo vòng, bộ lọc, danh sách lõi theo bài và biến thể nếu có | Xác minh quyền sử dụng, mùa, thời điểm, mức chi tiết và ý nghĩa thứ tự. Thống kê của cả bài không đại diện cho từng lõi |
| Giáo án biên soạn và dữ liệu cá nhân | Các mốc chuyển bài, ghi chú, công thức, liên kết tướng với tộc hệ và ngưỡng kích hoạt còn thiếu | Gắn nguồn và phiên bản. Chỉ tính mốc tộc hệ khi đã xác minh quy tắc, kể cả tướng trùng và ấn |
| Mã Đội, ảnh và video do người chơi cung cấp | Danh sách tướng, dữ kiện tại từng mốc, vùng ảnh và mức tin cậy | Kiểm tra đúng mùa, phân biệt dữ kiện máy đọc với dữ kiện đã xác nhận. Không đưa thông tin cá nhân vào thư viện chung |
| [Riot TFT Match History](https://developer.riotgames.com/docs/tft#match-history) | Trận đã kết thúc, đội hình cuối trận, thứ hạng | Tùy chọn về sau. Nếu tự nhóm bài và tính thống kê, ghi rõ cách tính và cỡ mẫu riêng. Không gán nhãn MetaTFT |

**Điểm cần xác minh đầu tiên.** Trang Comps cần JavaScript. Chưa xác nhận được API công khai, quyền tự động thu thập hay tái phân phối toàn bộ dữ liệu. [robots.txt](https://www.metatft.com/robots.txt) không trả lời các câu hỏi này. Ưu tiên API hoặc bản xuất được phép. Nếu chưa có, dùng Data Dragon và ba giáo án tự biên soạn để phát triển, kèm liên kết mở trang nguồn. Phần đồng bộ MetaTFT vẫn được ghi là chưa hoàn thành.

### Quy trình đồng bộ và đối soát

1. Tải vào vùng tạm trước trận. Lưu nguồn, thời điểm, mùa, bản vá kể cả bản vá phụ, chế độ, khu vực, rank, khoảng thời gian thống kê và đơn vị đo. Tuân thủ giới hạn nguồn và dừng khi bị từ chối.
2. Ghép theo mùa, loại đối tượng và ID chuẩn. Duy trì bảng đối chiếu ID từng nguồn. Không tự ghép theo tên gần giống. Tách định dạng theo phiên bản vì [Riot thay đổi cấu trúc Data Dragon từ 19.1](https://developer.riotgames.com/docs/tft#data-dragon).
3. Kiểm tra trùng bài, thiếu tướng, ô chồng nhau, icon lỗi, tỷ lệ sai đơn vị và bản vá không khớp. Dữ liệu thiếu hiển thị “Chưa có”. Không mặc định tần suất chọn là phần trăm.
4. Báo cáo số bài và biến thể ở nguồn, đã tải, hợp lệ, bị loại và lý do. Nếu nguồn không cho biết tổng số, ghi “Chưa xác minh độ đầy đủ”. Đối chiếu thủ công ít nhất ba bài khác lối chơi.
5. Chỉ thay bộ dữ liệu đang dùng khi kiểm tra đạt. Giữ bản tốt gần nhất khi mất mạng hoặc nguồn đổi cấu trúc. Đóng băng dữ liệu từ lúc ghim đến lúc bỏ ghim. Khi đổi mùa, lưu riêng bài cũ và cảnh báo trước khi mở.

### Dữ liệu nâng cấp trong SQLite

- `augments` lưu ID theo mùa, tên Việt và Anh, độ hiếm, mô tả theo phiên bản, biểu tượng và nhóm tác dụng. Phân biệt các bản thường, + và ++ nếu có.
- `augment_tiers` lưu ID lõi, vòng, hạng gốc và mã bộ dữ liệu. `comp_augments` lưu ID bài, biến thể, ID lõi, vòng, thứ tự trong nguồn và mã bộ dữ liệu. Đánh chỉ mục cho cả hai chiều. Dùng một bản ghi chung cho hai màn hình để tránh lệch kết quả.
- Mỗi bộ dữ liệu lưu nguồn, phạm vi phiên bản, thời điểm nhập và đường dẫn đối chiếu. Không tự gán bản vá hiện hành cho bản ghi chỉ có tên mùa. Khi cập nhật, báo riêng tỷ lệ ghép được ID lõi, số bài đã kiểm tra, số liên kết hợp lệ và phần còn thiếu. Giữ lịch sử để xem lại trận cũ.

## 3. Kiến trúc đề xuất

- **C# / .NET 10 / WPF** cho cửa sổ chính và overlay độc lập trên Windows. Dùng API cửa sổ của Windows cho phím tắt, hiển thị trên cùng và xử lý chuột. Không can thiệp vào tiến trình game.
- **Lớp dữ liệu** có bộ nhập riêng cho Data Dragon, MetaTFT và tệp giáo án JSON. Mỗi bộ nhập trả về cùng cấu trúc để giao diện dùng được kể cả khi một nguồn tạm ngừng.
- **SQLite và thư mục ảnh cục bộ** lưu danh mục, bộ dữ liệu theo phiên bản, thống kê, bảng quy đổi ID, giáo án, biến thể, ô cờ, đồ, ghi chú và cài đặt. Tách chỉnh sửa cá nhân khỏi bảng đồng bộ để cập nhật không ghi đè bài tự tạo.
- **Giáo án và nhắc nhở** lưu Mã Đội gắn với danh sách tướng, các thẻ hướng dẫn và tùy chọn âm thanh. Overlay nhận giáo án, tier list và liên kết đã lưu trước trận, bản nháp và thao tác của người chơi. Ba vị trí nâng cấp có trạng thái riêng trong bộ nhớ, không ghi nội dung từng ô vào lịch sử cá nhân.
- **Phân tích sau trận** chạy riêng trong cửa sổ chính, gồm đọc ảnh, xác nhận dữ kiện, so sánh phương án và lưu bài tập. Tách khỏi overlay, không truyền kết quả phân tích sang phiên chơi đang ghim. Tạm dừng phân tích video khi mở overlay để tránh ảnh hưởng hiệu năng.
- **Dịch vụ máy chủ** chỉ bổ sung khi cần giữ khóa bí mật hoặc đồng bộ cho nhiều người. Không đóng gói khóa Riot trong ứng dụng. Bản mẫu dùng dữ liệu tĩnh và tệp cục bộ.

### 3.1. Cách AI xử lý câu hỏi và trận đấu

Đề xuất dùng mô hình ngôn ngữ hỗ trợ tiếng Việt kết hợp truy xuất tài liệu đúng ngữ cảnh (RAG) và các hàm tính toán TFT. Bản đầu dùng kho kiến thức cập nhật được theo từng bản vá, chưa cần huấn luyện mô hình riêng.

1. **Xác định ngữ cảnh.** Phân loại câu hỏi theo chuyên đề, trước hay sau trận, phiên bản, vòng, bài, biến thể và lõi. Chuẩn hóa tên gọi tắt sang ID. Nếu tên mơ hồ, cho người chơi chọn lại. Khi đang ghim overlay, chỉ dùng nội dung đã lưu.
2. **Lấy căn cứ.** Tra SQLite bằng ID chính xác cho hạng, liên kết, mô tả và số liệu. Tìm đoạn giáo án liên quan trong tài liệu được phép sử dụng. Loại bản ghi sai mùa, sai phiên bản hoặc chưa xác minh. Chỉ đưa các dữ kiện liên quan vào ngữ cảnh AI.
3. **Tính và kiểm tra quy tắc.** Mã C# xử lý các phép tính kinh tế, chi phí lên cấp, điều kiện lõi và tộc hệ theo bộ quy tắc đã kiểm chứng của bản vá. Nếu đầu vào thiếu, bỏ phép tính và nêu phần thiếu. Không yêu cầu mô hình tự đoán số liệu.
4. **Viết và kiểm tra lời giải.** AI trả về dữ kiện, mã nguồn tham chiếu, lựa chọn, đánh đổi, điều kiện, điều chưa rõ và bài tập. Kiểm tra từng ID, hạng và số liệu đối với dữ liệu truy xuất. Loại nhận xét sai nguồn, dùng giải thích theo mẫu nếu không xác minh được. Chỉ lưu phản hồi cá nhân khi người chơi chọn lưu.
5. **Hoạt động ngoại tuyến.** Ưu tiên thử mô hình cục bộ sau khi đo RAM, thời gian phản hồi và chất lượng tiếng Việt trên máy đích. Khi chưa có mô hình khả dụng, vẫn tra cứu được tier list, liên kết và thẻ hướng dẫn theo mẫu. Nếu bổ sung dịch vụ AI trực tuyến, cần người chơi chủ động bật, xem trước dữ liệu sẽ gửi và xác nhận quyền sử dụng nguồn. Mặc định không gửi ảnh, video, tên tài khoản hay lịch sử ra ngoài.

## 4. Quy định và phạm vi trong trận

Theo [chính sách TFT của Riot](https://developer.riotgames.com/docs/tft#game-policy), chỉ dẫn thay đổi theo trạng thái trận đang chơi và công cụ thay người chơi thực hiện bài kiểm tra kỹ năng nằm ngoài phạm vi được chấp thuận. Giới hạn này áp dụng cả khi thông tin đến từ ảnh màn hình. Riot khuyến khích hướng dẫn trước trận và phân tích sau trận.

Thiết kế không quét màn hình trực tiếp để gợi ý cách chơi, tự dò shop, dựng cảnh báo theo diễn biến, đọc bộ nhớ game, theo dõi đối thủ, tự mua, roll hay xếp cờ. Người chơi tự điều khiển thẻ giáo án. Việc đánh dấu trong shop dùng chức năng tích hợp của TFT. Không hiển thị tỷ lệ thắng của Huyền Thoại hoặc lõi gắn với Huyền Thoại.

Chuẩn bị sơ đồ luồng và bản mẫu để đăng ký sản phẩm, gửi Riot xem xét qua [Developer Portal](https://developer.riotgames.com/) theo [chính sách chung](https://developer.riotgames.com/policies/general). Đưa thông báo pháp lý của Riot vào nơi dễ thấy. Riot liệt kê overlay dữ liệu tĩnh trong nhóm dùng khóa Production cần Riot Sign On (RSO). Xác nhận yêu cầu tích hợp cho bản phát hành trước khi phân phối. Chưa có phê duyệt cho ứng dụng này.

## 5. Lộ trình và tiêu chí nghiệm thu

| Mốc | Công việc và đầu ra | Điều kiện hoàn thành |
|---|---|---|
| 0 · Kiểm chứng | Kiểm tra nguồn dữ liệu, cửa sổ nổi và Mã Đội trên TFT PC hiện hành | Xác minh thao tác dán mã, bật nhắc và dấu trong shop. Kiểm tra xuyên chuột, tiêu điểm và ẩn hiện trên Windows |
| 1 · Dữ liệu và giáo án | Nhập danh mục và ba giáo án reroll, tiêu chuẩn, Fast 8. Làm tìm kiếm, lọc, xem chi tiết | Mỗi giáo án có hai hướng chơi và thẻ nhắc theo giai đoạn. Tìm không dấu và mở lại được khi mất mạng |
| 1A · Tier list và liên kết | Làm bộ lọc, tra cứu hai chiều và so sánh lõi. Dùng dữ liệu mẫu có nhãn khi nguồn còn chờ xác minh | Chọn bài → lõi → bài ban đầu giữ đúng phiên bản và biến thể. Kiểm tra cùng lõi khác vòng, cùng tên khác mùa, các bản + và ++, bài chưa có liên kết và lõi chưa xếp hạng |
| 1B · AI trước trận | Tra cứu theo bản vá, kiểm tra quy tắc, giải thích các hướng chơi và tạo thẻ luyện tập | Chạy bộ câu hỏi ở mục 5.1. Thử khi mất mạng và khi không có mô hình. Không tạo hạng hoặc liên kết thay nguồn |
| 2 · Xây đội hình | Bàn kéo thả, gắn đồ, lưu biến thể, nhập xuất JSON, liên kết và sao chép Mã Đội | Lưu đúng ô và đồ, bài gốc không đổi. Thử mã đúng, mã sai mùa và danh sách vừa chỉnh. Khi mã lỗi vẫn chọn tướng thủ công được |
| 3 · Overlay và lời nhắc | Ghim bài, mở bản nháp, khóa chuột, đọc lời nhắc và căn ba nhãn riêng trên từng thẻ nâng cấp | Thử kịch bản Fast 8, tắt tiếng và phím trùng. Lời nhắc không tự phát theo diễn biến. Đạt các kiểm thử mục 5.2 và gửi mẫu cho Riot xem xét trước khi phát hành |
| 3A · Coaching bằng ảnh | Đọc ảnh trận đã kết thúc, sửa kết quả nhận diện, đánh dấu trên ảnh và so sánh phương án | Đối chiếu tối thiểu 30 ảnh có nhãn ở hai độ phân giải. Công bố độ chính xác từng trường và tỷ lệ bỏ trống. Ảnh mờ phải cho sửa. Mọi nhận xét đều truy được về dữ kiện đã xác nhận |
| 3B · Xem lại video | Chọn các mốc trong bản ghi, xem chuỗi quyết định, lưu mục tiêu luyện tập | Thử video thiếu đoạn, mốc trùng và vùng bị che. Không kết luận đã bỏ lỡ tướng từ ảnh đơn. Xóa buổi xem lại giữ nguyên tệp gốc |
| 3C · AI sau trận | Phân tích các mốc đã xác nhận, so sánh quyết định chọn lõi, lưu bài tập và theo dõi tiến bộ | Mỗi nhận xét truy được đến bằng chứng. Không đoán hai lõi còn lại từ lõi đã chọn. Xóa lịch sử phải loại buổi đã xóa khỏi báo cáo |
| 4 · Đồng bộ đầy đủ | Kết nối nguồn MetaTFT đã xác minh, tải đội hình, tier list và liên kết bài với lõi | Báo cáo độ phủ riêng cho ba nhóm, đối chiếu cùng mùa và vòng. Nhóm chưa xác nhận quyền hoặc chưa rõ độ phủ vẫn ghi chờ xác minh |
| 5 · Phát hành thử | Đo hiệu năng, kiểm tra cập nhật và khôi phục, hoàn tất yêu cầu Riot và quyền dữ liệu, đóng gói Windows x64 | Chạy thử một trận ở chế độ cửa sổ không viền, không chặn nhấp khi khóa. Mục tiêu là thời gian phản hồi phím dưới 150 ms và mức giảm FPS trung bình dưới 5% khi so cùng điều kiện |

**Thứ tự ưu tiên.** Kiểm tra nguồn, Mã Đội và khả năng hiển thị ở mốc 0. Làm tra cứu nâng cấp trước AI để có dữ liệu đối chiếu. Bản dùng thử sau mốc 3 cần hoàn thành luồng tìm bài → so sánh lõi với AI → chỉnh bài → đánh dấu tướng bằng TFT → ghim giáo án → mở lời nhắc. Mốc 3A đến 3C bổ sung coaching sau trận. Có thể phát triển bằng giáo án tự biên soạn và dữ liệu kiểm thử có nhãn trong khi chờ xác minh MetaTFT. Mốc 4 là điều kiện để công bố đã tích hợp đầy đủ MetaTFT.

### 5.1. Kiểm thử AI trước khi phát hành

Chuẩn bị tối thiểu 30 tình huống có đáp án đối chiếu, chia đều giữa tra cứu và so sánh lõi, phân tích quyết định sau trận, và các trường hợp thiếu hoặc mâu thuẫn dữ liệu. Dùng dữ liệu mẫu có nhãn cố định để chạy lại khi đổi mô hình hoặc bản vá.

| Tình huống | Tiêu chí đạt |
|---|---|
| Lõi hạng cao nhưng chưa có trong danh sách gợi ý của bài | Nêu đúng hạng, không gán nhãn MetaTFT gợi ý. Giải thích giả định phải có điều kiện và nguồn mô tả lõi |
| Một lõi có hạng khác nhau theo vòng hoặc bản vá | Hiển thị đúng bản ghi của vòng đã chọn. Nếu chưa xác định được, nêu các trường hợp riêng hoặc yêu cầu chọn lại |
| Bản ghi thiếu lựa chọn hoặc ảnh mờ | Chỉ phân tích phần đã xác nhận, không suy ra lựa chọn bị bỏ lỡ |
| Mất kết nối, tài liệu sai mùa hoặc mô hình trả về ID lạ | Không hiện dữ kiện sai. Dùng bản hợp lệ đã lưu hoặc báo thiếu dữ liệu |
| Mở overlay trong khi đang phân tích | Không đưa phản hồi mới lên overlay, không đổi thứ tự gợi ý và không gửi dữ liệu trận trực tiếp |

Mục tiêu nghiệm thu là mọi hạng, số liệu và liên kết được hiển thị trong bộ thử đều khớp nguồn, không có trích dẫn giả. Kiểm tra thủ công lời giải tiếng Việt về tính dễ hiểu, điều kiện áp dụng và khả năng thực hiện bài tập. Ghi riêng số câu AI trả lời được, số câu báo thiếu căn cứ và số câu phải dùng mẫu để tránh đánh giá cao mô hình chỉ biết từ chối.

### 5.2. Kiểm thử overlay trên từng nâng cấp

1. Gán ba lõi khác hạng theo thứ tự trái, giữa, phải. Đối chiếu tên, hạng, vòng và liên kết với bài ghim ở từng vị trí. Thử cả khi không ghim bài, không có hạng hoặc thiếu liên kết.
2. Đổi thủ công ô giữa, hủy một lần rồi chọn lại. Nhãn cũ biến mất ngay khi mở tra cứu. Hai ô bên giữ nguyên. Lặp lại với ô trái và phải, kể cả hai lõi có tên gần giống.
3. Kiểm tra ở 1080p và 1440p với DPI 100%, 125% và 150%, chuyển màn hình và thay kích thước cửa sổ. Không che nút đổi, không chặn nhấp, không gửi thao tác đến game và không lấy tiêu điểm ngoài lúc người chơi chủ động mở tra cứu.
4. Đóng rồi mở lại, đổi vòng và thử Alt+Tab. Không hiện dữ liệu của vòng trước hoặc phủ lên ứng dụng khác. Khi ngắt mạng, dữ liệu đã lưu vẫn tra được và không phát sinh yêu cầu AI trực tiếp.
