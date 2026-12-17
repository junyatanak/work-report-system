using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using DailyWorkReport.Data;
using DailyWorkReport.Models;
using DailyWorkReport.Domain;
using DailyWorkReport.ViewModels.StandardWorkTime;
using Microsoft.AspNetCore.Authorization;
using DailyWorkReport.Constants;
using DailyWorkReport.Extensions;
using DailyWorkReport.ViewModels.Paging;
using ClosedXML.Excel;

namespace DailyWorkReport.Controllers
{
    [Authorize(Roles = Roles.Admin)]
    public class StandardWorkTimesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private const int MaxImportFileBytes = 5 * 1024 * 1024;
        private const int MaxErrorsToShow = 20;
        private static readonly string[] ExcelHeaders = { "WorkClass", "Process", "WorkPattern", "PcsPerHour" };

        public StandardWorkTimesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: StandardWorkTimes
        public async Task<IActionResult> Index(int page = 1)
        {
            var query = _context.StandardWorkTimes
            .OrderBy(s => s.WorkClass.Name)
            .ThenBy(s => s.Process.Name)
            .ThenBy(s => s.WorkPattern.Name)
            .Select(s => new StandardWorkTimeDisplayViewModel
            {
                Id = s.Id,
                WorkClassName = s.WorkClass.Name,
                ProcessName = s.Process.Name,
                WorkPatternName = s.WorkPattern.Name,
                StandardWorkTime = StandardWorkTimeConverter.ToPcsPerHour(s.StandardCycleSeconds)
            });

            var (items, paging) = await query.ToPagedAsync(page, PagingInfo.DefaultPageSize);

            return View(new PagedViewModel<StandardWorkTimeDisplayViewModel>
            {
                Items = items,
                Paging = paging
            });
        }

        // GET: StandardWorkTimes/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var vm = await _context.StandardWorkTimes
                .Include(s => s.Process)
                .Include(s => s.WorkClass)
                .Include(s => s.WorkPattern)
                .Select(s => new StandardWorkTimeDisplayViewModel
                {
                    Id = s.Id,
                    WorkClassName = s.WorkClass.Name,
                    ProcessName = s.Process.Name,
                    WorkPatternName = s.WorkPattern.Name,
                    StandardWorkTime = StandardWorkTimeConverter.ToPcsPerHour(s.StandardCycleSeconds)
                })
                .FirstOrDefaultAsync(m => m.Id == id);
            if (vm == null)
            {
                return NotFound();
            }

            return View(vm);
        }

        // GET: StandardWorkTimes/Create
        public IActionResult Create()
        {
            ViewData["ProcessId"] = new SelectList(_context.Processes, "Id", "Name");
            ViewData["WorkClassId"] = new SelectList(_context.WorkClasses, "Id", "Name");
            ViewData["WorkPatternId"] = new SelectList(_context.WorkPatterns, "Id", "Name");
            return View();
        }

        // POST: StandardWorkTimes/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("WorkClassId,ProcessId,WorkPatternId,StandardWorkTime")] StandardWorkTimeCreateViewModel vm)
        {
            if(await CombinationExistsAsync(vm.WorkClassId, vm.ProcessId, vm.WorkPatternId))
            {
                ModelState.AddModelError(string.Empty, "The combination of Work Class, Process, and Work Pattern must be unique.");
            }

            if (ModelState.IsValid)
            {
                var standardWorkTime = new StandardWorkTime
                {
                    WorkClassId = vm.WorkClassId,
                    ProcessId = vm.ProcessId,
                    WorkPatternId = vm.WorkPatternId,
                    StandardCycleSeconds = StandardWorkTimeConverter.ToStandardCycleSeconds(vm.StandardWorkTime)
                };
                _context.Add(standardWorkTime);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            ViewData["ProcessId"] = new SelectList(_context.Processes, "Id", "Name", vm.ProcessId);
            ViewData["WorkClassId"] = new SelectList(_context.WorkClasses, "Id", "Name", vm.WorkClassId);
            ViewData["WorkPatternId"] = new SelectList(_context.WorkPatterns, "Id", "Name", vm.WorkPatternId);
            return View(vm);
        }

        // GET: StandardWorkTimes/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var standardWorkTime = await _context.StandardWorkTimes.FindAsync(id);
            if (standardWorkTime == null)
            {
                return NotFound();
            }
            var vm = new StandardWorkTimeEditViewModel{
                WorkClassId = standardWorkTime.WorkClassId,
                ProcessId = standardWorkTime.ProcessId,
                WorkPatternId = standardWorkTime.WorkPatternId,
                StandardWorkTime = StandardWorkTimeConverter.ToPcsPerHour(standardWorkTime.StandardCycleSeconds)
            };

            ViewData["ProcessId"] = new SelectList(_context.Processes, "Id", "Name", standardWorkTime.ProcessId);
            ViewData["WorkClassId"] = new SelectList(_context.WorkClasses, "Id", "Name", standardWorkTime.WorkClassId);
            ViewData["WorkPatternId"] = new SelectList(_context.WorkPatterns, "Id", "Name", standardWorkTime.WorkPatternId);
            return View(vm);
        }

        // POST: StandardWorkTimes/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("WorkClassId,ProcessId,WorkPatternId,StandardWorkTime")] StandardWorkTimeEditViewModel vm)
        {
            if(await CombinationExistsAsync(vm.WorkClassId, vm.ProcessId, vm.WorkPatternId, id))
            {
                ModelState.AddModelError(string.Empty, "The combination of Work Class, Process, and Work Pattern must be unique.");
            }

            var standardWorkTime = await _context.StandardWorkTimes.FindAsync(id);
            if (standardWorkTime == null)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    standardWorkTime.WorkClassId = vm.WorkClassId;
                    standardWorkTime.ProcessId = vm.ProcessId;
                    standardWorkTime.WorkPatternId = vm.WorkPatternId;
                    standardWorkTime.StandardCycleSeconds = StandardWorkTimeConverter.ToStandardCycleSeconds(vm.StandardWorkTime);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!StandardWorkTimeExists(standardWorkTime.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            ViewData["ProcessId"] = new SelectList(_context.Processes, "Id", "Name", vm.ProcessId);
            ViewData["WorkClassId"] = new SelectList(_context.WorkClasses, "Id", "Name", vm.WorkClassId);
            ViewData["WorkPatternId"] = new SelectList(_context.WorkPatterns, "Id", "Name", vm.WorkPatternId);
            return View(vm);
        }

        // GET: StandardWorkTimes/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var vm = await _context.StandardWorkTimes
                .Include(s => s.Process)
                .Include(s => s.WorkClass)
                .Include(s => s.WorkPattern)
                .Select(s => new StandardWorkTimeDisplayViewModel
                {
                    Id = s.Id,
                    WorkClassName = s.WorkClass.Name,
                    ProcessName = s.Process.Name,
                    WorkPatternName = s.WorkPattern.Name,
                    StandardWorkTime = StandardWorkTimeConverter.ToPcsPerHour(s.StandardCycleSeconds)
                })
                .FirstOrDefaultAsync(m => m.Id == id);
            if (vm == null)
            {
                return NotFound();
            }

            return View(vm);
        }

        // POST: StandardWorkTimes/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var standardWorkTime = await _context.StandardWorkTimes.FindAsync(id);
            if (standardWorkTime != null)
            {
                _context.StandardWorkTimes.Remove(standardWorkTime);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> ExportExcel()
        {
            var rows = await _context.StandardWorkTimes
                .AsNoTracking()
                .OrderBy(x => x.WorkClass.Name)
                .ThenBy(x => x.Process.Name)
                .ThenBy(x => x.WorkPattern.Name)
                .Select(x => new
                {
                    WorkClassName = x.WorkClass.Name,
                    ProcessName = x.Process.Name,
                    WorkPatternName = x.WorkPattern.Name,
                    x.StandardCycleSeconds
                })
                .ToListAsync();

                using var workbook = new XLWorkbook();
                var ws = workbook.Worksheets.Add("StandardWorkTimes");

                for (var i = 0; i < ExcelHeaders.Length; i++)
                {
                    ws.Cell(1, i + 1).Value = ExcelHeaders[i];
                }
                ws.Row(1).Style.Font.Bold = true;

                var r = 2;
                foreach (var row in rows)
                {
                    ws.Cell(r, 1).Value = row.WorkClassName;
                    ws.Cell(r, 2).Value = row.ProcessName;
                    ws.Cell(r, 3).Value = row.WorkPatternName;

                    var pcsPerHour = StandardWorkTimeConverter.ToPcsPerHour(row.StandardCycleSeconds);
                    if (pcsPerHour.HasValue)
                    {
                        ws.Cell(r, 4).Value = pcsPerHour.Value;
                    }

                    r++;
                }

                ws.Column(4).Style.NumberFormat.Format = "0.00";
                ws.SheetView.FreezeRows(1);
                ws.RangeUsed()?.SetAutoFilter();
                ws.Columns().AdjustToContents();

                using var stream = new MemoryStream();
                workbook.SaveAs(stream);

                return File(
                    stream.ToArray(),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"StandardWorkTimes_{DateTime.Now:yyyyMMdd}.xlsx");    

        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportExcel(IFormFile? file)
        {
            if (file is null || file.Length == 0)
            {
                TempData["ImportErrors"] = new[] { "Please select an Excel file." };
                return RedirectToAction(nameof(Index));
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ImportErrors"] = new[] { "Only .xlsx files are supported." };
                return RedirectToAction(nameof(Index));
            }

            if (file.Length > MaxImportFileBytes)
            {
                TempData["ImportErrors"] = new[] { $"The file is too large (max {MaxImportFileBytes / (1024 * 1024)} MB)." };
                return RedirectToAction(nameof(Index));
            }

            var masters = await _context.StandardWorkTimes
                .Include(x => x.WorkClass)
                .Include(x => x.Process)
                .Include(x => x.WorkPattern)
                .ToDictionaryAsync(x => (x.WorkClass.Name, x.Process.Name, x.WorkPattern.Name));

            var errors = new List<string>();
            var updates = new List<(StandardWorkTime Entity, decimal? Seconds)>();
            var seen = new HashSet<(string, string, string)>();

            try
            {
                using var input = file.OpenReadStream();
                using var workbook = new XLWorkbook(input);
                var ws = workbook.Worksheets.First();

                for (var i = 0; i < ExcelHeaders.Length; i++)
                {
                    if (!string.Equals(ws.Cell(1, i + 1).GetString().Trim(), ExcelHeaders[i], StringComparison.OrdinalIgnoreCase))
                    {
                        TempData["ImportErrors"] = new[]
                        {
                            $"Invalid header. Expected columns: {string.Join(", ", ExcelHeaders)}. " +
                            "Please use a file exported from this screen."
                        };
                        return RedirectToAction(nameof(Index));
                    }
                }

                var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
                for (var r = 2; r <= lastRow; r++)
                {
                    var workClass = CodeNormalizer.Normalize(ws.Cell(r, 1).GetString().Trim());
                    var process = CodeNormalizer.Normalize(ws.Cell(r, 2).GetString().Trim());
                    var workPattern = CodeNormalizer.Normalize(ws.Cell(r, 3).GetString().Trim());

                    if (workClass.Length == 0 && process.Length == 0 && workPattern.Length == 0 && ws.Cell(r, 4).IsEmpty())
                    {
                        continue;                        
                    }

                    var key = (workClass, process, workPattern);
                    var label = $"{workClass} / {process} / {workPattern}";

                    if (!masters.TryGetValue(key, out var entity))
                    {
                        errors.Add($"Row {r}: combination not found ({label}).");
                        continue;
                    }
                    if (!seen.Add(key))
                    {
                        errors.Add($"Row {r}: duplicated combination in the file ({label}).");
                        continue;
                    }
                    if (!TryReadStandardCycleSeconds(ws.Cell(r, 4), out var seconds, out var error))
                    {
                        errors.Add($"Row {r}: {error} ({label}).");
                        continue;
                    }

                    updates.Add((entity, seconds));
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException)
            {
                TempData["ImportErrors"] = new[] { "The file could not be read as an Excel workbook." };
                return RedirectToAction(nameof(Index));
            }

            if (errors.Count > 0)
            {
                var shown = errors.Take(MaxErrorsToShow).ToList();
                if (errors.Count > MaxErrorsToShow)
                {
                    shown.Add($"...and {errors.Count - MaxErrorsToShow} more error(s).");
                }
                TempData["ImportErrors"] = shown;
                return RedirectToAction(nameof(Index));
            }

            if (updates.Count == 0)
            {
                TempData["ImportErrors"] = new[] { "The file contains no data rows."};
                return RedirectToAction(nameof(Index));
            }

            var changed = 0;
            foreach (var (entity, seconds) in updates)
            {
                if(entity.StandardCycleSeconds == seconds)
                {
                    continue;
                }

                entity.StandardCycleSeconds = seconds;
                changed++;
            }

            if (changed > 0)
            {
                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException)
                {
                    TempData["ImportErrors"] = new[] { "The import failed and no changes were saved. Please try again." };
                    return RedirectToAction(nameof(Index));
                }
            }

            TempData["ImportSuccess"] = $"{changed} row(s) updated, {updates.Count - changed} row(s) unchanged.";
            return RedirectToAction(nameof(Index));        
        
        }



        private bool StandardWorkTimeExists(int id)
        {
            return _context.StandardWorkTimes.Any(e => e.Id == id);
        }
        private async Task<bool> CombinationExistsAsync(
            int workClassId,
            int processId,
            int workPatternId,
            int? excludeId = null)
        {
            return await _context.StandardWorkTimes.AnyAsync(x =>
                x.WorkClassId == workClassId &&
                x.ProcessId == processId &&
                x.WorkPatternId == workPatternId &&
                (!excludeId.HasValue || x.Id != excludeId.Value));
        }

        private static bool TryReadStandardCycleSeconds(IXLCell cell, out decimal? seconds, out string error)
        {
            seconds = null;
            error = string.Empty;

            if (cell.IsEmpty() || string.IsNullOrWhiteSpace(cell.GetString()))
            {
                return true;
            }

            decimal pcsPerHour;
            if (cell.DataType == XLDataType.Number)
            {
                pcsPerHour = (decimal)cell.GetDouble();
            }
            else if (!decimal.TryParse(cell.GetString().Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out pcsPerHour))
            {
                error = "PcsPerHour is not a valid number";
                return false;
            }

            if (pcsPerHour <= 0)
            {
                error = "PcsPerHour must be greater than 0";
                return false;
            }

            var converted = StandardWorkTimeConverter.ToStandardCycleSeconds(pcsPerHour);
            if (converted is null or > 9_999_999.99m)
            {
                error = "PcsPerHour is too small";
                return false;
            }

            seconds = converted;
            return true;
        }
        
    }
}
