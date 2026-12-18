using System.Collections.Generic;
using System.Threading.Tasks;
using DoAnCS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DoAnCS.Controllers
{
    /// <summary>
    /// Trung tâm Hướng nghiệp IT: Thống kê Mức lương & Thị trường IT (Hybrid) + Trắc nghiệm Định hướng nghề IT 6 trục
    /// </summary>
    [AllowAnonymous]
    public class CareerController : Controller
    {
        private readonly ICareerInsightsService _careerService;

        public CareerController(ICareerInsightsService careerService)
        {
            _careerService = careerService;
        }

        /// <summary>
        /// Trang Thống kê Mức lương & Thị trường IT (Hybrid: Jobs DB + Báo cáo tham chiếu IT VN)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> SalaryInsights(string? level = "Junior", string? city = null)
        {
            var vm = await _careerService.BuildSalaryInsightsAsync(level, city);
            return View(vm);
        }

        /// <summary>
        /// Trang Trắc nghiệm Định hướng nghề nghiệp IT (18 câu — 6 trục năng lực IT + Radar Chart)
        /// </summary>
        [HttpGet]
        public IActionResult Orientation()
        {
            var quiz = _careerService.LoadOrientationQuiz();
            return View(quiz);
        }

        /// <summary>
        /// API chấm điểm 18 câu trắc nghiệm định hướng IT trả về JSON 6 trục & Top 3 lộ trình
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EvaluateOrientation([FromBody] Dictionary<int, int>? answers)
        {
            var result = _careerService.EvaluateOrientation(answers ?? new Dictionary<int, int>());
            return Json(new { success = true, data = result });
        }
    }
}
