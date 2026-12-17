using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SkillSnap.Api.Data;
using SkillSnap.Api.Models;
using System.Security.Claims;

namespace SkillSnap.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProjectsController : ControllerBase
{
    private readonly SkillSnapContext _context;
    private readonly IMemoryCache _cache;
    private readonly ILogger<ProjectsController> _logger;
    private readonly UserManager<ApplicationUser> _userManager;

    private const string CacheKey = "projects";

    public ProjectsController(
        SkillSnapContext context,
        IMemoryCache cache,
        ILogger<ProjectsController> logger,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _cache = cache;
        _logger = logger;
        _userManager = userManager;
    }

    // GET: api/projects - Public access with caching
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Project>>> GetProjects()
    {
        if (!_cache.TryGetValue(CacheKey, out List<Project>? projects))
        {
            _logger.LogInformation(
                "CACHE MISS: Projects data not found in cache. Fetching from database.");

            projects = await _context.Projects
                .AsNoTracking()
                .ToListAsync();

            var cacheOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(5));

            _cache.Set(CacheKey, projects, cacheOptions);

            _logger.LogInformation(
                "Projects data loaded from database and cached for 5 minutes.");
        }
        else
        {
            _logger.LogInformation(
                "CACHE HIT: Projects data retrieved from memory cache.");
        }

        return Ok(projects);
    }

    // POST: api/projects - Authenticated access
    [Authorize]
    [HttpPost]
    public async Task<ActionResult<Project>> AddProject(Project newProject)
    {
        var user = await GetCurrentUserAsync();

        if (user?.PortfolioUserId == null)
        {
            return Forbid();
        }

        // Regular users can only create projects in their own portfolio.
        // Admins may specify another existing portfolio.
        var portfolioUserId = user.PortfolioUserId.Value;

        if (User.IsInRole("Admin") && newProject.PortfolioUserId > 0)
        {
            var targetPortfolio = await _context.PortfolioUsers
                .AnyAsync(p => p.Id == newProject.PortfolioUserId);

            if (!targetPortfolio)
            {
                return BadRequest(new
                {
                    message = "The specified portfolio does not exist."
                });
            }

            portfolioUserId = newProject.PortfolioUserId;
        }

        newProject.PortfolioUserId = portfolioUserId;

        _context.Projects.Add(newProject);
        await _context.SaveChangesAsync();

        _cache.Remove(CacheKey);

        _logger.LogInformation(
            "Projects cache invalidated after adding a new project.");

        return Ok(newProject);
    }

    // PUT: api/projects/{id} - Authenticated access
    [Authorize]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateProject(
        int id, Project updatedProject)
    {
        var project = await _context.Projects.FindAsync(id);

        if (project == null)
        {
            return NotFound(new
            {
                message = "Project not found."
            });
        }

        var user = await GetCurrentUserAsync();

        if (user?.PortfolioUserId == null)
        {
            return Forbid();
        }

        // Only Admins or the portfolio owner can update this project.
        if (!User.IsInRole("Admin") &&
            project.PortfolioUserId != user.PortfolioUserId.Value)
        {
            return Forbid();
        }

        // Ownership is deliberately not changed by an update request.
        project.Title = updatedProject.Title;
        project.Description = updatedProject.Description;
        project.ImageUrl = updatedProject.ImageUrl;

        await _context.SaveChangesAsync();

        _cache.Remove(CacheKey);

        _logger.LogInformation(
            "Projects cache invalidated after updating project {ProjectId}.",
            id);

        return Ok(project);
    }

    // DELETE: api/projects/{id} - Authenticated access
    [Authorize]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteProject(int id)
    {
        var project = await _context.Projects.FindAsync(id);

        if (project == null)
        {
            return NotFound(new
            {
                message = "Project not found."
            });
        }

        var user = await GetCurrentUserAsync();

        if (user?.PortfolioUserId == null)
        {
            return Forbid();
        }

        // Only Admins or the portfolio owner can delete this project.
        if (!User.IsInRole("Admin") &&
            project.PortfolioUserId != user.PortfolioUserId.Value)
        {
            return Forbid();
        }

        _context.Projects.Remove(project);
        await _context.SaveChangesAsync();

        _cache.Remove(CacheKey);

        _logger.LogInformation(
            "Projects cache invalidated after deleting project {ProjectId}.",
            id);

        return NoContent();
    }

    private async Task<ApplicationUser?> GetCurrentUserAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        return await _userManager.FindByIdAsync(userId);
    }
}
