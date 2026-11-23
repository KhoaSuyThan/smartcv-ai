using System.Threading.Tasks;
using DoAnCS.Models.Dtos;
using DoAnCS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DoAnCS.Controllers
{
    /// <summary>
    /// Controller & REST API phục vụ Bảng Kanban theo dõi tiến trình ứng tuyển của ứng viên (SMARTCV-19).
    /// </summary>
    [Authorize(Roles = "User,Admin")]
    public class ApplicationTrackerController : BaseController
    {
        private readonly IApplicationKanbanService _kanbanService;

        public ApplicationTrackerController(IApplicationKanbanService kanbanService)
        {
            _kanbanService = kanbanService;
        }

        [HttpGet("/ApplicationTracker")]
        public IActionResult Index()
        {
            return RedirectToAction("Applications", "Account");
        }

        [HttpGet("/api/application-tracker/board")]
        public async Task<IActionResult> GetBoard()
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập để xem bảng Kanban." });
            }

            var board = await _kanbanService.GetBoardAsync(CurrentUserId);
            return Ok(board);
        }

        [HttpPost("/api/application-tracker/move")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MoveCard([FromBody] KanbanMoveRequestDto? request)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "Dữ liệu chuyển trạng thái không hợp lệ." });
            }

            var result = await _kanbanService.MoveCardAsync(CurrentUserId, request);
            return ToActionResult(result);
        }

        [HttpPost("/api/application-tracker/rollback")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RollbackCard([FromBody] KanbanRollbackRequestDto? request)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "Mã thẻ theo dõi không hợp lệ." });
            }

            var result = await _kanbanService.RollbackLastTransitionAsync(CurrentUserId, request.TrackerId);
            return ToActionResult(result);
        }

        [HttpGet("/api/application-tracker/{trackerId:int}/history")]
        public async Task<IActionResult> GetHistory(int trackerId)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            var result = await _kanbanService.GetHistoryAsync(CurrentUserId, trackerId);
            return ToActionResult(result);
        }

        [HttpPost("/api/application-tracker/config")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateConfig([FromBody] UpdateKanbanConfigRequestDto? request)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "Thông tin cấu hình chuyển trạng thái không hợp lệ." });
            }

            var result = await _kanbanService.UpdateConfigAsync(CurrentUserId, request);
            return ToActionResult(result);
        }

        [HttpPost("/api/application-tracker/link-resume")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LinkResume([FromBody] KanbanLinkResumeRequestDto? request)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "Thông tin liên kết CV không hợp lệ." });
            }

            var result = await _kanbanService.LinkResumeAsync(CurrentUserId, request);
            return ToActionResult(result);
        }

        [HttpPost("/api/application-tracker/note")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateNote([FromBody] KanbanUpdateNoteRequestDto? request)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "Nội dung ghi chú không hợp lệ." });
            }

            var result = await _kanbanService.UpdateNoteAsync(CurrentUserId, request);
            return ToActionResult(result);
        }

        private IActionResult ToActionResult<T>(KanbanOperationResult<T> result)
        {
            return StatusCode(result.StatusCode, new
            {
                success = result.Success,
                message = result.Message,
                data = result.Data
            });
        }
    }
}
