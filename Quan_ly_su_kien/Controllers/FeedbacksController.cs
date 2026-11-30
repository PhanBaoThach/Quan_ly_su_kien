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

        // GET: /Feedbacks/Index (Trang quản lý đánh giá dành cho Ban tổ chức & Admin)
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

        // POST: /Feedbacks/Create (Thành viên gửi đánh giá sau khi tham gia sự kiện)
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int eventId, int rating, string comment)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            // Kiểm tra người dùng đã đặt vé hợp lệ cho sự kiện này chưa
            bool hasRegistered = await _context.Registrations
                .AnyAsync(r => r.EventId == eventId && r.UserId == user.Id && r.Status == "Confirmed");

            if (!hasRegistered)
            {
                TempData["ErrorMessage"] = "Bạn chỉ có thể đánh giá những sự kiện mình đã đăng ký tham gia!";
                return RedirectToAction("EventDetail", "Home", new { id = eventId });
            }

            var feedback = new EventFeedback
            {
                EventId = eventId,
                UserId = user.Id,
                Rating = Math.Clamp(rating, 1, 5),
                Comment = comment?.Trim() ?? string.Empty,
                IsHidden = false,
                CreatedAt = DateTime.Now
            };

            _context.EventFeedbacks.Add(feedback);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Cảm ơn bạn đã gửi đánh giá cho sự kiện!";
            return RedirectToAction("EventDetail", "Home", new { id = eventId });
        }

        // POST: /Feedbacks/ToggleHide/5 (Ẩn hoặc hiện bình luận vi phạm)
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

        // POST: /Feedbacks/Delete/5 (Xóa phản hồi)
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
    }
}