using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TireboluSpor.Data;
using TireboluSpor.Services;

namespace TireboluSpor.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _db;
    private readonly WeatherService _weather;

    public HomeController(AppDbContext db, WeatherService weather)
    {
        _db = db;
        _weather = weather;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.Weather = await _weather.GetAsync();
        var branches = await _db.Branches.AsNoTracking().Where(b => b.AktifMi).OrderBy(b => b.Ad).ToListAsync();
        return View(branches);
    }
}
