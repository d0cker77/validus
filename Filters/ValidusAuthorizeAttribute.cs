
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ValidusWeb.Filters
{
    public class AdminOnlyAttribute : Attribute, IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var http = context.HttpContext;
            var session = http.Session;

            var role = session.GetString("UserRole") ?? "";
            var isAdminFlag = session.GetInt32("IsAdmin"); // varsa 1 admin

            var isAdmin =
                role.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
                (isAdminFlag.HasValue && isAdminFlag.Value == 1);

            // login değilse ya da admin değilse
            if (!isAdmin)
            {
                // Tercih 1: AccessDenied sayfasına yönlendir
                context.Result = new RedirectToActionResult("AccessDenied", "Account", null);

                // Tercih 2: JSON/403 döndürmek istersen:
                // context.Result = new ForbidResult();

                return;
            }

            await next();
        }
    }
}
