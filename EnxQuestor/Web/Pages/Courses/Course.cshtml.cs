using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Abstractions;
using Domain.Scenarios;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Web.Identity;

namespace Web.Pages.Courses;

public class CourseModel : PageModel
{
    public AppDbContext _context { get; set; }
    public IAttemptService _attempts { get; set; }
    public UserManager<ApplicationUser> _userManager { get; set; }
    public Domain.Courses.Course? course { get; set; }
    
    public CourseModel(
        AppDbContext db,
        IAttemptService attempts,
        UserManager<ApplicationUser> userManager)
    {
        _context = db;
        _attempts = attempts;
        _userManager = userManager;
    }
    public async Task<IActionResult> OnGet(string id, CancellationToken ct)
    {
            course = await _context.Courses
                .Where(s => s.IsPublished && s.Id.ToString() == id)
                .FirstOrDefaultAsync(ct);
            return course is null ? NotFound() : Page();
    }
}