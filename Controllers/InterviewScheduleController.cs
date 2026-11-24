using System.Text;
using System.Threading.Tasks;
using DoAnCS.Models.Dtos;
using DoAnCS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DoAnCS.Controllers
{
    /// <summary>
    /// REST API quản lý Lịch phỏng vấn theo múi giờ, nhắc hẹn và Ghi chú tuyển dụng riêng tư (SMARTCV-21).
    /// </summary>
    [Authorize(Roles = "User,Admin")]
    public class InterviewScheduleController : BaseController
    {
        private readonly IInterviewScheduleService _scheduleService;

        public InterviewScheduleController(IInterviewScheduleService scheduleService)
        {
            _scheduleService = scheduleService;
        }

        [HttpGet("/api/interview-schedule")]
        public async Task<IActionResult> GetOverview()
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Vui lòng đăng nhập để xem lịch phỏng vấn." });
            }

            var overview = await _scheduleService.GetOverviewAsync(CurrentUserId);
            return Ok(overview);
        }

        [HttpGet("/api/interview-schedule/tracker/{trackerId:int}")]
        public async Task<IActionResult> GetByTracker(int trackerId)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            var result = await _scheduleService.GetByTrackerAsync(CurrentUserId, trackerId);
            return ToActionResult(result);
        }

        [HttpGet("/api/interview-schedule/channel-status")]
        public IActionResult GetChannelStatus()
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            return Ok(new { success = true, data = _scheduleService.GetExternalChannelStatus() });
        }

        [HttpPost("/api/interview-schedule")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateEvent([FromBody] CreateInterviewEventRequestDto? request)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "Thông tin lịch phỏng vấn không hợp lệ." });
            }

            var result = await _scheduleService.CreateEventAsync(CurrentUserId, request);
            return ToActionResult(result);
        }

        [HttpPut("/api/interview-schedule/{eventId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateEvent(int eventId, [FromBody] UpdateInterviewEventRequestDto? request)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "Thông tin cập nhật lịch phỏng vấn không hợp lệ." });
            }

            var result = await _scheduleService.UpdateEventAsync(CurrentUserId, eventId, request);
            return ToActionResult(result);
        }

        [HttpPost("/api/interview-schedule/{eventId:int}/toggle-reminder")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleReminder(int eventId, [FromBody] ToggleReminderRequestDto? request)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            if (request == null)
            {
                return BadRequest(new { success = false, message = "Yêu cầu bật/tắt nhắc hẹn không hợp lệ." });
            }

            var result = await _scheduleService.ToggleReminderAsync(CurrentUserId, eventId, request);
            return ToActionResult(result);
        }

        [HttpDelete("/api/interview-schedule/{eventId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteEvent(int eventId)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            var result = await _scheduleService.DeleteEventAsync(CurrentUserId, eventId);
            return ToActionResult(result);
        }

        [HttpGet("/api/interview-schedule/{eventId:int}/ics")]
        public async Task<IActionResult> DownloadIcs(int eventId)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized();
            }

            var result = await _scheduleService.BuildIcsContentAsync(CurrentUserId, eventId);
            if (!result.Success)
            {
                return StatusCode(result.StatusCode, new { success = false, message = result.Message });
            }

            var bytes = Encoding.UTF8.GetBytes(result.Data.Content);
            return File(bytes, "text/calendar; charset=utf-8", result.Data.FileName);
        }

        [HttpGet("/api/recruitment-notes")]
        public async Task<IActionResult> GetNotes([FromQuery] int? trackerId)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            var result = await _scheduleService.GetNotesAsync(CurrentUserId, trackerId);
            return ToActionResult(result);
        }

        [HttpPost("/api/recruitment-notes")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateNote([FromBody] CreateRecruitmentNoteRequestDto? request)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "Thông tin ghi chú tuyển dụng không hợp lệ." });
            }

            var result = await _scheduleService.CreateNoteAsync(CurrentUserId, request);
            return ToActionResult(result);
        }

        [HttpPut("/api/recruitment-notes/{noteId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateNote(int noteId, [FromBody] UpdateRecruitmentNoteRequestDto? request)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new { success = false, message = "Thông tin cập nhật ghi chú không hợp lệ." });
            }

            var result = await _scheduleService.UpdateNoteAsync(CurrentUserId, noteId, request);
            return ToActionResult(result);
        }

        [HttpDelete("/api/recruitment-notes/{noteId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteNote(int noteId)
        {
            if (CurrentUserId <= 0)
            {
                return Unauthorized(new { success = false, message = "Phiên đăng nhập đã hết hạn." });
            }

            var result = await _scheduleService.DeleteNoteAsync(CurrentUserId, noteId);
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
