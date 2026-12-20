namespace Optimizer {
    /// <summary>
    /// About tab text for Copy Queue (EN / VI / zh-Hans), kept in its
    /// own file so wording updates never touch engine or UI code.
    /// </summary>
    internal static class CopyQueueAboutContent {
        internal static string Text()
        {
            LanguageCode lang = OptionsHelper.CurrentOptions != null
                ? OptionsHelper.CurrentOptions.LanguageCode
                : LanguageCode.EN;
            if (lang == LanguageCode.VN) return Vietnamese;
            if (lang == LanguageCode.CN) return Chinese;
            return English;
        }

        const string English =
@"COPY QUEUE - ABOUT

WHAT IT DOES
Copy Queue runs several copy jobs one after another (a queue). Each job has sources (files/folders, drag-and-drop works), one destination (local folder or SMB/UNC path such as \\NAS\Backup\MyPC), a mode and options. A folder source is copied as destination\<folder name>. Jobs run sequentially: on the same disk this is usually faster and always easier to reason about than parallel copies fighting for one disk or one network link.

THE EIGHT MODES (least to most dangerous)
1. Diff (No overwrite): copy only files missing at the destination. Safest.
2. Diff (Size/Date): copy when size or modified time differs. The everyday backup mode; fast because it compares metadata only.
3. Diff (Newer): copy only when the source is newer than the destination.
4. Copy (Overwrite): copy everything, overwriting. Preview + confirmation when many files would be overwritten.
5. Sync (Size/Date): make the destination mirror the source, including removing destination files that no longer exist in the source. Dangerous: preview, typed confirmation and a delete threshold are mandatory; removed files go to a timestamped quarantine folder by default.
6. Move (Overwrite) / 7. Move (No overwrite): copy, verify SHA-256, and only then delete the source file. A source file is never deleted before its destination copy is proven identical.
8. Delete all: remove everything matched in the chosen sources. Most dangerous: preview, typed confirmation, quarantine/Recycle Bin by default. This is not secure erasure - use Secure Erase for that.

SAFETY GATES
Preview (listing) shows copy/overwrite/skip/delete before anything changes, and is mandatory before Sync, Move, Delete all and large overwrites. Root folders, Windows system folders and the app folder are blocked as destinations; destination inside a source and source = destination are blocked. Copies are written to a temporary file first and moved into place only when complete, so a cancelled copy never looks finished. The audit log records every file; a job with errors is reported as finished with errors, never as fake success.

DIFF VS HASH (FIPS 180-4)
Diff Size/Date trusts file metadata: very fast, but two different files with the same size and timestamp would be skipped, and clock skew between machines can mislead date comparisons. SHA-256 (defined in FIPS 180-4) hashes the actual bytes: equal hashes are practical proof of identical content, different hashes prove the files differ. Verify SHA-256 re-reads source and destination after copying; it roughly doubles read work, so use it for important data and always for Move.

FILTERS, BUFFER, LINKS, LONG PATHS
Include/exclude patterns use wildcards (*.docx, *.tmp, node_modules) matched against file name and relative path. Buffer size is the chunk read/written at once; bigger helps large files up to a point, then only uses RAM. Symlinks and junctions are not followed (they can loop or escape the chosen scope) and are logged as skipped. Paths longer than 260 characters use the Windows \\?\ prefix. NTFS notes: this tool copies file data and modified time; it does not copy ACL permissions or Alternate Data Streams, so destination files inherit the destination folder's permissions - check them after a restore, especially on SMB shares.

SMB BACKUP AND SCHEDULING (ISO/IEC 27001 A.8.13 / A.8.10, practical level)
For scheduled backup, a NAS SMB share is the usual main destination, plus a rotated USB disk kept offline as a second copy (the 3-2-1 idea). Use a dedicated backup account that can write only to its own backup folder, enable SMB3 signing/encryption and disable SMB1 on the NAS, and remember ransomware on the PC can reach any writable share - NAS snapshots and an offline copy are what save you. A single mirror is fragile: if a file is deleted at the source, Sync removes it from the mirror too, so keep dated versions or quarantine. Scheduling uses Windows Task Scheduler (tasks under \AIO_Tools_ITHelpdesk\CopyQueue) running the app headless with a job file, exit codes and a log file; 'run missed task' (StartWhenAvailable) catches up after the PC was off or asleep, and network failures are retried a bounded number of times. SMB passwords are never stored in plaintext: they are DPAPI-protected for your Windows account and removed from exported presets. Deleting old backups/quarantine follows the same care as A.8.10 information deletion: know what you remove, log it, and use Secure Erase when data must be unrecoverable. This guidance supports those controls; it is not a claim of ISO certification.
";

        const string Vietnamese =
@"HÀNG CHỜ SAO CHÉP - GIỚI THIỆU

CHỨC NĂNG
Copy Queue chạy nhiều lệnh sao chép (job) lần lượt theo hàng chờ. Mỗi job gồm nguồn (file/thư mục, kéo-thả được), một đích (thư mục local hoặc đường dẫn SMB/UNC như \\NAS\Backup\MyPC), chế độ và tùy chọn. Thư mục nguồn được chép thành đích\<tên thư mục>. Job chạy tuần tự: trên cùng một ổ đĩa thường nhanh hơn và luôn dễ kiểm soát hơn chạy song song tranh nhau một ổ đĩa/mạng.

TÁM CHẾ ĐỘ (từ ít đến nhiều nguy hiểm)
1. Diff (Không ghi đè): chỉ chép file chưa có ở đích. An toàn nhất.
2. Diff (Size/Date): chép khi khác kích thước hoặc ngày sửa. Chế độ sao lưu hằng ngày; nhanh vì chỉ so thông tin file.
3. Diff (Newer): chỉ chép khi nguồn mới hơn đích.
4. Copy (Ghi đè): chép tất cả, ghi đè file trùng. Có xem trước + xác nhận khi ghi đè nhiều file.
5. Sync (Size/Date): đích giống hệt nguồn, gồm xóa file ở đích không còn ở nguồn. Nguy hiểm: bắt buộc xem trước, gõ xác nhận và ngưỡng xóa; file bị xóa mặc định vào thư mục cách ly có dấu thời gian.
6. Move (Ghi đè) / 7. Move (Không ghi đè): chép, kiểm chứng SHA-256, rồi mới xóa file nguồn. Không bao giờ xóa nguồn trước khi bản đích được chứng minh giống hệt.
8. Delete all: xóa mọi thứ khớp trong nguồn đã chọn. Nguy hiểm nhất: xem trước, gõ xác nhận, mặc định cách ly/Thùng rác. Đây không phải xóa an toàn - việc đó dùng Secure Erase.

CỔNG AN TOÀN
Xem trước (listing) hiện chép/ghi đè/bỏ qua/xóa trước khi thay đổi bất cứ thứ gì, và bắt buộc trước Sync, Move, Delete all và ghi đè lớn. Thư mục gốc, thư mục hệ thống Windows và thư mục app bị chặn làm đích; đích nằm trong nguồn và nguồn = đích bị chặn. File chép vào file tạm trước, xong mới chuyển vào vị trí thật, nên chép bị hủy không bao giờ trông như đã xong. Nhật ký kiểm toán ghi từng file; job có lỗi báo là hoàn thành có lỗi, không bao giờ báo thành công giả.

DIFF VÀ HASH (FIPS 180-4)
Diff Size/Date tin vào thông tin file: rất nhanh, nhưng hai file khác nội dung mà trùng kích thước và ngày sửa sẽ bị bỏ qua, và đồng hồ lệch giữa các máy có thể làm so sánh ngày sai. SHA-256 (chuẩn FIPS 180-4) băm nội dung thật: hash bằng nhau là bằng chứng thực tế nội dung giống hệt, hash khác chứng minh file khác nhau. Verify SHA-256 đọc lại nguồn và đích sau khi chép; tốn thêm khoảng gấp đôi việc đọc, nên dùng cho dữ liệu quan trọng và luôn dùng cho Move.

BỘ LỌC, BUFFER, LIÊN KẾT, ĐƯỜNG DẪN DÀI
Mẫu include/exclude dùng ký tự đại diện (*.docx, *.tmp, node_modules) khớp tên file và đường dẫn tương đối. Buffer là kích thước mỗi khối đọc/ghi; lớn hơn giúp file lớn đến một mức rồi chỉ tốn RAM. Symlink/junction không được đi theo (có thể vòng lặp hoặc thoát phạm vi đã chọn) và được ghi nhật ký bỏ qua. Đường dẫn dài hơn 260 ký tự dùng tiền tố \\?\ của Windows. Lưu ý NTFS: công cụ chép dữ liệu file và ngày sửa; không chép quyền ACL hay Alternate Data Streams, nên file đích thừa hưởng quyền của thư mục đích - hãy kiểm tra sau khi khôi phục, nhất là trên SMB.

SAO LƯU SMB VÀ HẸN GIỜ (ISO/IEC 27001 A.8.13 / A.8.10, mức thực hành)
Sao lưu theo lịch: NAS qua SMB là đích chính thường dùng, cộng một ổ USB xoay vòng cất offline làm bản thứ hai (tinh thần 3-2-1). Dùng tài khoản sao lưu riêng chỉ ghi được vào thư mục của nó, bật ký/mã hóa SMB3 và tắt SMB1 trên NAS, và nhớ mã độc tống tiền trên PC chạm được mọi share ghi được - snapshot của NAS và bản offline mới cứu được bạn. Một bản gương duy nhất rất mong manh: file bị xóa ở nguồn thì Sync cũng xóa ở gương, nên giữ phiên bản theo ngày hoặc cách ly. Hẹn giờ dùng Windows Task Scheduler (task trong \AIO_Tools_ITHelpdesk\CopyQueue) chạy app ẩn theo file job, có mã kết quả và nhật ký; 'chạy bù khi lỡ lịch' (StartWhenAvailable) bắt kịp sau khi máy tắt/ngủ, lỗi mạng được thử lại số lần giới hạn. Mật khẩu SMB không bao giờ lưu chữ thường: được DPAPI bảo vệ theo tài khoản Windows và bị loại khỏi preset xuất ra. Xóa bản sao lưu/cách ly cũ cũng cẩn thận như A.8.10 xóa thông tin: biết mình xóa gì, ghi nhật ký, và dùng Secure Erase khi dữ liệu phải không khôi phục được. Hướng dẫn này hỗ trợ các kiểm soát đó; không phải tuyên bố đạt chứng nhận ISO.
";

        const string Chinese =
@"复制队列 - 关于

功能
复制队列依次运行多个复制任务（job）。每个任务包含源（文件/文件夹，可拖放）、一个目标（本地文件夹或 SMB/UNC 路径，如 \\NAS\Backup\MyPC）、模式和选项。文件夹源复制为 目标\<文件夹名>。任务顺序运行：在同一磁盘上通常更快，也比并行争抢一块磁盘/一条网络更易掌控。

八种模式（从低危到高危）
1. Diff（不覆盖）：只复制目标缺少的文件。最安全。
2. Diff（大小/日期）：大小或修改时间不同才复制。日常备份模式；只比较元数据，所以快。
3. Diff（较新）：源比目标新才复制。
4. Copy（覆盖）：全部复制并覆盖。大量覆盖时需预览+确认。
5. Sync（大小/日期）：目标与源完全一致，包括删除目标中源已不存在的文件。危险：必须预览、输入确认并有删除阈值；删除的文件默认进入带时间戳的隔离文件夹。
6. Move（覆盖）/ 7. Move（不覆盖）：复制、校验 SHA-256 后才删除源文件。目标副本被证明一致之前绝不删除源。
8. Delete all：删除所选源中匹配的全部内容。最危险：预览、输入确认，默认隔离/回收站。这不是安全擦除 - 那请用 Secure Erase。

安全门
预览（listing）在任何更改前显示复制/覆盖/跳过/删除，Sync、Move、Delete all 和大量覆盖前强制预览。根文件夹、Windows 系统文件夹和应用文件夹禁止作为目标；目标位于源内、源=目标均被阻止。复制先写入临时文件，完成才移入正式位置，因此取消的复制绝不会看似完成。审计日志记录每个文件；有错误的任务报告为“完成但有错误”，绝不假报成功。

DIFF 与 HASH（FIPS 180-4）
Diff 大小/日期信任文件元数据：非常快，但内容不同而大小和时间相同的文件会被跳过，机器时钟偏差也会误导日期比较。SHA-256（FIPS 180-4 定义）对实际字节做哈希：哈希相同是内容一致的实际证明，哈希不同证明文件不同。Verify SHA-256 在复制后重读源和目标；读取工作约翻倍，因此用于重要数据，Move 时始终使用。

过滤器、缓冲区、链接、长路径
Include/exclude 模式使用通配符（*.docx、*.tmp、node_modules），匹配文件名和相对路径。缓冲区是每次读/写的块大小；对大文件有帮助但超过某点只占内存。不跟随 symlink/junction（可能循环或逃出所选范围），并记录为跳过。超过 260 字符的路径使用 Windows \\?\ 前缀。NTFS 说明：本工具复制文件数据和修改时间；不复制 ACL 权限或 Alternate Data Streams，因此目标文件继承目标文件夹权限 - 恢复后请检查，SMB 共享上尤其如此。

SMB 备份与计划（ISO/IEC 27001 A.8.13 / A.8.10，实践层面）
计划备份通常以 NAS SMB 共享为主要目标，再加一块离线轮换 USB 硬盘作第二副本（3-2-1 理念）。使用只能写入其自身备份文件夹的专用备份账号，在 NAS 上启用 SMB3 签名/加密并禁用 SMB1，并记住 PC 上的勒索软件能触及任何可写共享 - NAS 快照和离线副本才是救星。单一镜像很脆弱：源删除文件，Sync 也会从镜像删除，因此保留按日期版本或隔离。计划使用 Windows 任务计划程序（任务位于 \AIO_Tools_ITHelpdesk\CopyQueue）以无界面方式按任务文件运行应用，带退出码和日志；“错过后尽快运行”（StartWhenAvailable）在关机/睡眠后补跑，网络失败有限次重试。SMB 密码从不明文存储：由 DPAPI 按您的 Windows 账号保护，并从导出的预设中移除。删除旧备份/隔离同样遵循 A.8.10 信息删除的谨慎：清楚删除什么、记录日志，数据必须不可恢复时用 Secure Erase。本指南支持这些控制；并非声称获得 ISO 认证。
";
    }
}
