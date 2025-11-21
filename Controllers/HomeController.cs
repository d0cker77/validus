
using Microsoft.AspNetCore.Mvc;

namespace ValidusWeb.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index() => View();
    }

}
