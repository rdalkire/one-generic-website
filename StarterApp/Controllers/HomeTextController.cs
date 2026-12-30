using StarterApp.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LibForBlog.BlogModels;
using Microsoft.AspNetCore.Authorization;
using Core.Blog;
using StarterApp.Infrastructure;

namespace StarterApp.Controllers
{
    [Authorize(Policy = "ContentEditors")]
    public class HomeTextController : Controller
    {
        private readonly SomeDbContext _context;
        private readonly IHomeTextStore _store;

        public HomeTextController(SomeDbContext context, IHomeTextStore store)
        {
            _context = context;
            _store = store;
        }

        // GET: HomeText
        public async Task<IActionResult> Index()
        {
              return _context.HomeText != null ? 
                          View(await _context.HomeText.ToListAsync()) :
                          Problem(
                            "Entity set 'SomeDbContext.HomeText' is null.");
        }

        // GET: HomeText/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null || _context.HomeText == null)
            {
                return NotFound();
            }

            var homeText = await _context.HomeText
                .FirstOrDefaultAsync(m => m.Id == id);
            if (homeText == null)
            {
                return NotFound();
            }

            return View(homeText);
        }

        // GET: HomeText/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: HomeText/Create
        // To protect from overposting attacks, enable the specific properties 
        // you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Id,Name,Value")] HomeText homeText)
        {
            if (ModelState.IsValid)
            {
                var result = new CreateOrReplaceHomeText(_store).Execute(
                    new CreateOrReplaceHomeTextRequest(
                        (HomeTextName)homeText.Name,
                        homeText.Value ?? string.Empty));
                if (!result.Succeeded)
                {
                    ModelState.AddModelError(nameof(homeText.Value), "A valid value is required.");
                    return View(homeText);
                }
                return RedirectToAction(nameof(Index));
            }
            return View(homeText);
        }

        // GET: HomeText/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null || _context.HomeText == null)
            {
                return NotFound();
            }

            var homeText = await _context.HomeText.FindAsync(id);
            if (homeText == null)
            {
                return NotFound();
            }
            return View(homeText);
        }

        // POST: HomeText/Edit/5
        // To protect from overposting attacks, enable the specific properties 
        // you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, 
            [Bind("Id,Name,Value")] HomeText homeText)
        {
            if (id != homeText.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {   
                var result = new EditHomeText(_store).Execute(
                    new EditHomeTextRequest(
                        id,
                        (HomeTextName)homeText.Name,
                        homeText.Value ?? string.Empty));
                if (result.Error == HomeTextValidationError.NotFound)
                    return NotFound();
                if (result.Error == HomeTextValidationError.NameConflict)
                {
                    ModelState.AddModelError(nameof(homeText.Name),
                        "Another record already uses this name.");
                    return View(homeText);
                }
                if (!result.Succeeded)
                {
                    ModelState.AddModelError(nameof(homeText.Value),
                        "A valid value is required.");
                    return View(homeText);
                }
                return RedirectToAction(nameof(Index));
            }
            return View(homeText);
        }

        // GET: HomeText/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null || _context.HomeText == null)
            {
                return NotFound();
            }

            var homeText = await _context.HomeText
                .FirstOrDefaultAsync(m => m.Id == id);
            if (homeText == null)
            {
                return NotFound();
            }

            return View(homeText);
        }

        // POST: HomeText/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var result = new DeleteHomeText(_store).Execute(id);
            if (!result.Succeeded)
                return NotFound();
            return RedirectToAction(nameof(Index));
        }

        private bool HomeTextExists(int id)
        {
          return (_context.HomeText?.Any(e => e.Id == id)).GetValueOrDefault();
        }
    }
}
