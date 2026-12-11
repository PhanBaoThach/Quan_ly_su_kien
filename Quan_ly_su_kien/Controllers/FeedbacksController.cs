using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quan_ly_su_kien.Data;
using Quan_ly_su_kien.Models;

namespace Quan_ly_su_kien.Controllers
{
    public class FeedbacksController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public FeedbacksController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /Feedbacks/Index - Trang quản lý & kiểm duyệt đánh giá cho Admin/Organizer
        [Authorize(Roles = "Organizer,Admin")]
        public async Task<IActionResult> Index(int? eventId, int? rating)
        {
            var events = await _context.Events.ToListAsync();
            ViewBag.Events = events;
            ViewBag.SelectedEventId = eventId;
            ViewBag.SelectedRating = rating;

            var query = _context.EventFeedbacks
                .Include(f => f.Event)
                .Include(f => f.User)
                .AsQueryable();

            if (eventId.HasValue && eventId.Value > 0)
            {
                query = query.Where(f => f.EventId == eventId.Value);
            }

            if (rating.HasValue && rating.Value >= 1 && rating.Value <= 5)
            {
                query = query.Where(f => f.Rating == rating.Value);
            }

            var feedbacks = await query
                .OrderByDescending(f => f.CreatedAt)
                .ToListAsync();

            ViewBag.TotalFeedbacks = feedbacks.Count;
            ViewBag.AverageRating = feedbacks.Any() ? Math.Round(feedbacks.Average(f => f.Rating), 1) : 0;
            ViewBag.HiddenCount = feedbacks.Count(f => f.IsHidden);

            return View(feedbacks);
        }

        // POST: /Feedbacks/Create - Ai đăng nhập cũng bình luận được
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int eventId, int rating, string comment)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            if (string.IsNullOrWhiteSpace(comment))
            {
                TempData["ErrorMessage"] = "Vui lòng nhập nội dung bình luận!";
                return RedirectToAction("EventDetail", "Home", new { id = eventId });
            }

            var feedback = new EventFeedback
            {
                EventId = eventId,
                UserId = user.Id,
                Rating = Math.Clamp(rating, 1, 5),
                Comment = comment.Trim(),
                IsHidden = false,
                CreatedAt = DateTime.Now
            };

            _context.EventFeedbacks.Add(feedback);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã đăng bình luận của bạn!";
            return RedirectToAction("EventDetail", "Home", new { id = eventId });
        }

        // POST: /Feedbacks/ToggleHide/5 - Admin/Organizer ẩn hoặc hiện bình luận
        [HttpPost]
        [Authorize(Roles = "Organizer,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleHide(int id)
        {
            var feedback = await _context.EventFeedbacks.FindAsync(id);
            if (feedback == null) return NotFound();

            feedback.IsHidden = !feedback.IsHidden;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = feedback.IsHidden
                ? "Đã ẩn phản hồi khỏi trang chi tiết sự kiện."
                : "Đã hiển thị lại phản hồi công khai.";

            return RedirectToAction(nameof(Index));
        }

        // POST: /Feedbacks/Delete/5 - Admin/Organizer xóa bình luận từ trang quản lý
        [HttpPost]
        [Authorize(Roles = "Organizer,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var feedback = await _context.EventFeedbacks.FindAsync(id);
            if (feedback == null) return NotFound();

            _context.EventFeedbacks.Remove(feedback);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã xóa phản hồi thành công!";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Feedbacks/DeleteComment - Chính chủ hoặc Admin/Organizer xóa tại trang chi tiết sự kiện
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteComment(int id)
        {
            var feedback = await _context.EventFeedbacks.FindAsync(id);
            if (feedback == null) return NotFound();

            var currentUser = await _userManager.GetUserAsync(User);
            bool isAdminOrOrg = User.IsInRole("Admin") || User.IsInRole("Organizer");

            if (currentUser == null || (feedback.UserId != currentUser.Id && !isAdminOrOrg))
            {
                return Forbid();
            }

            int eventId = feedback.EventId;
            _context.EventFeedbacks.Remove(feedback);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã xóa bình luận.";
            return RedirectToAction("EventDetail", "Home", new { id = eventId });
        }
    }
}