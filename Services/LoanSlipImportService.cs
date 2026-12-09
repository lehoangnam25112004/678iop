using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using _678iop.Data;
using _678iop.Models;
using _678iop.ViewModels;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace _678iop.Services;

public sealed class LoanSlipImportException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed class LoanSlipImportService(
    ApplicationDbContext dbContext,
    IMemoryCache cache,
    ILogger<LoanSlipImportService> logger)
{
    private const long MaximumFileSize = 5 * 1024 * 1024;
    private const long MaximumUncompressedSize = 30 * 1024 * 1024;
    private const int MaximumRows = 2000;
    private const string CachePrefix = "loan-slip-import:";
    private static readonly string[] Headers = ["Code", "BorrowerName", "LoanDate", "DueDate", "LoanFee", "BookCode"];
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy"];

    public byte[] CreateTemplate()
    {
        using var workbook = new XLWorkbook();
        var data = workbook.Worksheets.Add("Data");
        var instructions = workbook.Worksheets.Add("Instructions");
        for (var index = 0; index < Headers.Length; index++)
        {
            data.Cell(1, index + 1).Value = Headers[index];
            instructions.Cell(5, index + 1).Value = Headers[index];
        }

        data.Range(1, 1, 1, Headers.Length).Style.Font.Bold = true;
        data.Range(1, 1, 1, Headers.Length).Style.Fill.BackgroundColor = XLColor.LightBlue;
        data.SheetView.FreezeRows(1);
        data.Range(1, 1, 1, Headers.Length).SetAutoFilter();
        data.Columns(1, Headers.Length).Width = 20;
        data.Column(1).Style.NumberFormat.Format = "@";
        data.Column(6).Style.NumberFormat.Format = "@";
        instructions.Cell(1, 1).Value = "Nhập dữ liệu ở trang Data từ dòng 2, giữ nguyên tên cột.";
        instructions.Cell(2, 1).Value = "Mã phiếu và mã sách phải là văn bản; mã sách phải tồn tại. Mã phiếu phân biệt chữ hoa/thường và không được trùng trong tệp.";
        instructions.Cell(3, 1).Value = "Ngày: yyyy-MM-dd, dd/MM/yyyy hoặc ô ngày Excel. Phí: số không âm, tối đa 2 chữ số thập phân.";
        instructions.Cell(4, 1).Value = "Ví dụ (hãy nhập mã sách thực tế):";
        instructions.Cell(6, 1).Value = "PM-EXAMPLE";
        instructions.Cell(6, 2).Value = "Bạn đọc mẫu";
        instructions.Cell(6, 3).Value = "2026-01-05";
        instructions.Cell(6, 4).Value = "2026-01-19";
        instructions.Cell(6, 5).Value = 10000;
        instructions.Cell(6, 6).Value = "SACH001";
        instructions.Columns().AdjustToContents();
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    public async Task<LoanSlipImportPreview> PreviewAsync(IFormFile? file, string ownerId)
    {
        ValidateFile(file);
        using var stream = file!.OpenReadStream();
        using var workbook = LoadWorkbook(stream);
        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new LoanSlipImportException("Tệp Excel không có trang tính.");
        var headers = ReadHeaders(worksheet);
        var missing = Headers.Where(header => !headers.ContainsKey(header)).ToArray();
        if (missing.Length > 0)
        {
            throw new LoanSlipImportException($"Thiếu cột bắt buộc: {string.Join(", ", missing)}.");
        }

        var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 1;
        if (lastRow - 1 > MaximumRows)
        {
            throw new LoanSlipImportException($"Mỗi lần chỉ nhập tối đa {MaximumRows} dòng.");
        }

        var rows = new List<ParsedRow>();
        for (var number = 2; number <= lastRow; number++)
        {
            if (!worksheet.Row(number).CellsUsed().Any())
            {
                continue;
            }
            rows.Add(ParseRow(worksheet, number, headers));
        }
        if (rows.Count == 0)
        {
            throw new LoanSlipImportException("Tệp Excel chưa có dòng dữ liệu.");
        }

        var repeatedCodes = rows.Where(row => row.Preview.Code.Length > 0)
            .GroupBy(row => row.Preview.Code, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var row in rows.Where(row => repeatedCodes.Contains(row.Preview.Code)))
        {
            row.Preview.Errors.Add("Mã phiếu xuất hiện nhiều lần trong tệp.");
        }

        var books = await LoadBooksAsync(rows.Select(row => row.BookCode));
        foreach (var row in rows.Where(row => row.BookCode.Length > 0))
        {
            if (books.TryGetValue(row.BookCode, out var bookId))
            {
                row.Form.BookId = bookId;
            }
            else
            {
                row.Preview.Errors.Add($"Không tìm thấy mã sách '{row.BookCode}'.");
            }
        }

        foreach (var row in rows)
        {
            var results = new List<ValidationResult>();
            var context = new ValidationContext(row.Form);
            Validator.TryValidateObject(row.Form, context, results, validateAllProperties: true);
            results.AddRange(row.Form.Validate(context));
            row.Preview.Errors.AddRange(results.Select(result => result.ErrorMessage ?? "Dữ liệu không hợp lệ.").Distinct());
        }

        var existing = await LoadExistingAsync(rows.Select(row => row.Form.Code));
        foreach (var row in rows)
        {
            row.Preview.IsDuplicate = existing.ContainsKey(row.Form.Code);
        }

        var token = string.Empty;
        if (rows.All(row => row.Preview.Errors.Count == 0))
        {
            token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var records = rows.Select(row => new ImportRecord(
                row.Form.Code, row.Form.BorrowerName, row.Form.LoanDate!.Value,
                row.Form.DueDate!.Value, row.Form.LoanFee!.Value, row.BookCode, row.Form.BookId!.Value)).ToArray();
            cache.Set(CachePrefix + token, new PendingImport(ownerId, records, existing), TimeSpan.FromMinutes(20));
        }

        return new LoanSlipImportPreview { Token = token, Rows = rows.Select(row => row.Preview).ToArray() };
    }

    public async Task<string> ConfirmAsync(string? token, string ownerId, bool overwrite)
    {
        if (string.IsNullOrWhiteSpace(token) ||
            !cache.TryGetValue<PendingImport>(CachePrefix + token, out var pending) ||
            pending is null || pending.OwnerId != ownerId ||
            Interlocked.Exchange(ref pending.Consumed, 1) != 0)
        {
            throw new LoanSlipImportException("Bản xem trước đã hết hạn hoặc không hợp lệ. Hãy tải lại tệp.");
        }
        cache.Remove(CachePrefix + token);

        try
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync();
            var books = await LoadBooksAsync(pending.Rows.Select(row => row.BookCode));
            var current = await LoadExistingAsync(pending.Rows.Select(row => row.Code));
            if (pending.Rows.Any(row => !books.TryGetValue(row.BookCode, out var id) || id != row.BookId) ||
                current.Count != pending.Existing.Count ||
                current.Any(pair => !pending.Existing.TryGetValue(pair.Key, out var original) || pair.Value != original))
            {
                throw new LoanSlipImportException("Dữ liệu đã thay đổi sau khi xem trước. Không có dòng nào được ghi; hãy tải lại tệp.");
            }

            var codes = pending.Rows.Select(row => row.Code).ToArray();
            var entities = (await dbContext.LoanSlips.Where(loan => codes.Contains(loan.Code)).ToListAsync())
                .ToDictionary(loan => loan.Code, StringComparer.Ordinal);
            var added = 0;
            var updated = 0;
            var skipped = 0;
            foreach (var row in pending.Rows)
            {
                if (entities.TryGetValue(row.Code, out var loan))
                {
                    if (!overwrite)
                    {
                        skipped++;
                        continue;
                    }
                    updated++;
                }
                else
                {
                    loan = new LoanSlip { Code = row.Code };
                    dbContext.LoanSlips.Add(loan);
                    added++;
                }

                loan.BorrowerName = row.BorrowerName;
                loan.LoanDate = row.LoanDate;
                loan.DueDate = row.DueDate;
                loan.LoanFee = row.LoanFee;
                loan.BookId = row.BookId;
            }

            await dbContext.SaveChangesAsync();
            await transaction.CommitAsync();
            return $"Đã thêm {added} phiếu mượn, cập nhật {updated}, bỏ qua {skipped} dòng trùng mã.";
        }
        catch (DbUpdateException exception)
        {
            logger.LogWarning(exception, "Loan slip import could not be committed.");
            throw new LoanSlipImportException("Không thể ghi dữ liệu. Không có dòng nào được ghi; hãy kiểm tra dữ liệu và tải lại tệp.", exception);
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode is 5 or 6)
        {
            logger.LogWarning(exception, "Loan slip import encountered a database lock.");
            throw new LoanSlipImportException("Cơ sở dữ liệu đang bận. Không có dòng nào được ghi; hãy tải lại tệp và thử lại.", exception);
        }
    }

    private async Task<Dictionary<string, int>> LoadBooksAsync(IEnumerable<string> bookCodes)
    {
        var codes = bookCodes.Where(code => code.Length > 0).Distinct(StringComparer.Ordinal).ToArray();
        return await dbContext.Books.AsNoTracking().Where(book => codes.Contains(book.Code))
            .ToDictionaryAsync(book => book.Code, book => book.Id, StringComparer.Ordinal);
    }

    private async Task<Dictionary<string, LoanState>> LoadExistingAsync(IEnumerable<string> loanCodes)
    {
        var codes = loanCodes.Where(code => code.Length > 0).Distinct(StringComparer.Ordinal).ToArray();
        return await dbContext.LoanSlips.AsNoTracking().Where(loan => codes.Contains(loan.Code))
            .ToDictionaryAsync(loan => loan.Code,
                loan => new LoanState(loan.Id, loan.BorrowerName, loan.LoanDate, loan.DueDate, loan.LoanFee, loan.BookId),
                StringComparer.Ordinal);
    }

    private static ParsedRow ParseRow(IXLWorksheet sheet, int number, IReadOnlyDictionary<string, int> headers)
    {
        var errors = new List<string>();
        var code = ReadText(sheet.Cell(number, headers["Code"]), "Mã phiếu", errors, requireText: true);
        var borrower = ReadText(sheet.Cell(number, headers["BorrowerName"]), "Tên người mượn", errors);
        var bookCode = ReadText(sheet.Cell(number, headers["BookCode"]), "Mã sách", errors, requireText: true);
        var loanCell = sheet.Cell(number, headers["LoanDate"]);
        var dueCell = sheet.Cell(number, headers["DueDate"]);
        var feeCell = sheet.Cell(number, headers["LoanFee"]);
        var loanDate = ReadDate(loanCell, "Ngày mượn", errors);
        var dueDate = ReadDate(dueCell, "Hạn trả", errors);
        var fee = ReadFee(feeCell, errors);
        var preview = new LoanSlipImportPreviewRow
        {
            RowNumber = number, Code = code, BorrowerName = borrower, BookCode = bookCode,
            LoanDate = loanDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? DisplayCell(loanCell),
            DueDate = dueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? DisplayCell(dueCell),
            LoanFee = fee?.ToString(CultureInfo.InvariantCulture) ?? DisplayCell(feeCell)
        };
        preview.Errors.AddRange(errors);
        if (bookCode.Length == 0 || bookCode.Length > 30)
        {
            preview.Errors.Add("Mã sách bắt buộc và không được vượt quá 30 ký tự.");
        }

        return new ParsedRow(preview, new LoanSlipFormViewModel
        {
            Code = code, BorrowerName = borrower, LoanDate = loanDate, DueDate = dueDate, LoanFee = fee
        }, bookCode);
    }

    private static string ReadText(IXLCell cell, string label, List<string> errors, bool requireText = false)
    {
        if (cell.HasFormula)
        {
            errors.Add($"{label} không được là công thức.");
            return string.Empty;
        }
        if (requireText && !cell.IsEmpty() && cell.DataType != XLDataType.Text)
        {
            errors.Add($"{label} phải là văn bản để giữ nguyên ký tự.");
        }
        return cell.GetString().Trim();
    }

    private static DateOnly? ReadDate(IXLCell cell, string label, List<string> errors)
    {
        if (cell.HasFormula)
        {
            errors.Add($"{label} không được là công thức.");
            return null;
        }
        if (cell.DataType == XLDataType.DateTime)
        {
            var date = cell.GetDateTime();
            if (date.TimeOfDay == TimeSpan.Zero)
            {
                return DateOnly.FromDateTime(date);
            }
        }
        else if (cell.DataType == XLDataType.Text &&
                 DateOnly.TryParseExact(cell.GetString().Trim(), DateFormats, CultureInfo.InvariantCulture,
                     DateTimeStyles.None, out var date))
        {
            return date;
        }
        errors.Add($"{label} phải là ngày Excel hoặc theo định dạng yyyy-MM-dd / dd/MM/yyyy.");
        return null;
    }

    private static decimal? ReadFee(IXLCell cell, List<string> errors)
    {
        if (cell.HasFormula)
        {
            errors.Add("Phí mượn không được là công thức.");
            return null;
        }
        var value = cell.DataType == XLDataType.Number
            ? cell.GetDouble().ToString("R", CultureInfo.InvariantCulture)
            : cell.DataType == XLDataType.Text ? cell.GetString().Trim() : string.Empty;
        if (decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint |
            NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var fee))
        {
            return fee;
        }
        errors.Add("Phí mượn phải là số hợp lệ (dùng dấu chấm thập phân).");
        return null;
    }

    private static string DisplayCell(IXLCell cell)
    {
        return cell.HasFormula ? "(công thức)" : cell.GetFormattedString(CultureInfo.InvariantCulture);
    }

    private static Dictionary<string, int> ReadHeaders(IXLWorksheet worksheet)
    {
        var headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in worksheet.Row(1).CellsUsed())
        {
            if (cell.HasFormula)
            {
                throw new LoanSlipImportException("Tiêu đề cột không được là công thức.");
            }
            var header = cell.GetString().Trim();
            if (header.Length > 0 && !headers.TryAdd(header, cell.Address.ColumnNumber))
            {
                throw new LoanSlipImportException($"Cột '{header}' bị lặp trong dòng tiêu đề.");
            }
        }
        return headers;
    }

    private static void ValidateFile(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            throw new LoanSlipImportException("Vui lòng chọn tệp Excel cần nhập.");
        }
        if (!string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new LoanSlipImportException("Chỉ chấp nhận tệp Excel .xlsx.");
        }
        if (file.Length > MaximumFileSize)
        {
            throw new LoanSlipImportException("Tệp Excel không được vượt quá 5 MB.");
        }
        try
        {
            using var stream = file.OpenReadStream();
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            if (archive.Entries.Count == 0 || archive.Entries.Count > 1000)
            {
                throw new LoanSlipImportException("Tệp Excel có nội dung không hợp lệ hoặc quá lớn.");
            }
            long totalSize = 0;
            foreach (var entry in archive.Entries)
            {
                if (entry.Length > MaximumUncompressedSize - totalSize)
                {
                    throw new LoanSlipImportException("Tệp Excel có nội dung không hợp lệ hoặc quá lớn.");
                }
                totalSize += entry.Length;
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentOutOfRangeException)
        {
            throw new LoanSlipImportException("Tệp tải lên không phải tệp .xlsx hợp lệ.", exception);
        }
    }

    private XLWorkbook LoadWorkbook(Stream stream)
    {
        try
        {
            using (var validationStream = new MemoryStream())
            {
                stream.CopyTo(validationStream);
                validationStream.Position = 0;
                using var document = SpreadsheetDocument.Open(validationStream, false);
                if (document.WorkbookPart?.Workbook is null)
                {
                    throw new LoanSlipImportException("Không thể đọc tệp Excel. Hãy kiểm tra định dạng và thử lại.");
                }
            }
            stream.Position = 0;
            return new XLWorkbook(stream);
        }
        catch (Exception exception) when (
            exception is IOException or ArgumentException or FormatException or System.Xml.XmlException ||
            (exception is NullReferenceException && exception.TargetSite?.DeclaringType?.Assembly == typeof(XLWorkbook).Assembly) ||
            (exception.GetType().Namespace ?? string.Empty).StartsWith("DocumentFormat.OpenXml", StringComparison.Ordinal) ||
            (exception.GetType().Namespace ?? string.Empty).StartsWith("ClosedXML.Excel", StringComparison.Ordinal))
        {
            logger.LogWarning(exception, "Could not read uploaded loan slip workbook.");
            throw new LoanSlipImportException("Không thể đọc tệp Excel. Hãy kiểm tra định dạng và thử lại.", exception);
        }
    }

    private sealed record ParsedRow(LoanSlipImportPreviewRow Preview, LoanSlipFormViewModel Form, string BookCode);
    private sealed record ImportRecord(string Code, string BorrowerName, DateOnly LoanDate, DateOnly DueDate,
        decimal LoanFee, string BookCode, int BookId);
    private sealed record LoanState(int Id, string BorrowerName, DateOnly LoanDate, DateOnly DueDate, decimal LoanFee, int BookId);
    private sealed class PendingImport(string ownerId, ImportRecord[] rows, Dictionary<string, LoanState> existing)
    {
        public string OwnerId { get; } = ownerId;
        public ImportRecord[] Rows { get; } = rows;
        public Dictionary<string, LoanState> Existing { get; } = existing;
        public int Consumed;
    }
}
