using Infrastructure.Routing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Web.Pages.Courses;

public static class CalendarPageUrls
{
    public static string CourseIndex(this IUrlHelper url)
        => url.PageUrl("/Courses/CoursesIndex", nameof(CoursesIndexModel.OnGet));
}
public class CoursesIndexModel : PageModel
{
    public void OnGet()
    {
        
    }
}