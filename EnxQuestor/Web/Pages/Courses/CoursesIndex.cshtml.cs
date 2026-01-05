using Infrastructure.Routing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Web.Pages.Courses;

public static class CalendarPageUrls
{
    public static string CoursesIndex(this IUrlHelper url)
        => url.PageUrl("/Courses/CoursesIndex", nameof(CoursesIndexModel.OnGet));
    public static string CaourseIndex(this IUrlHelper url, string id)
        => url.PageUrl("/Courses/Course", nameof(CoursesIndexModel.OnGet), new {id});
}
public class CoursesIndexModel : PageModel
{
    public void OnGet()
    {
        
    }
}