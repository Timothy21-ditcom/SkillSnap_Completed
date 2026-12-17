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
public class SkillsController : ControllerBase
{
    private readonly SkillSnapContext _context;
    private readonly IMemoryCache _cache;
    private readonly ILogger<SkillsController> _logger;
    private readonly UserManager<ApplicationUser> _userManager;

    private const string CacheKey = "skills";

    public SkillsController(
        SkillSnapContext context,
        IMemoryCache cache,
        ILogger<SkillsController> logger,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _cache = cache;
        _logger = logger;
        _userManager = userManager;
    }

    // GET: api/skills - Public access with caching
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Skill>>> GetSkills()
    {
        if (!_cache.TryGetValue(CacheKey, out List<Skill>? skills))
        {
            _logger.LogInformation(
                "CACHE MISS: Skills data not found in cache. Fetching from database.");

            skills = await _context.Skills
                .AsNoTracking()
                .ToListAsync();

            var cacheOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(5));

            _cache.Set(CacheKey, skills, cacheOptions);

            _logger.LogInformation(
                "Skills data loaded from database and cached for 5 minutes.");
        }
        else
        {
            _logger.LogInformation(
                "CACHE HIT: Skills data retrieved from memory cache.");
        }

        return Ok(skills);
    }

    // POST: api/skills - Authenticated access
    [Authorize]
    [HttpPost]
    public async Task<ActionResult<Skill>> AddSkill(Skill newSkill)
    {
        var user = await GetCurrentUserAsync();

        if (user?.PortfolioUserId == null)
        {
            return Forbid();
        }

        // Regular users can only create skills in their own portfolio.
        // Admins may specify another existing portfolio.
        var portfolioUserId = user.PortfolioUserId.Value;

        if (User.IsInRole("Admin") && newSkill.PortfolioUserId > 0)
        {
            var targetPortfolio = await _context.PortfolioUsers
                .AnyAsync(p => p.Id == newSkill.PortfolioUserId);

            if (!targetPortfolio)
            {
                return BadRequest(new
                {
                    message = "The specified portfolio does not exist."
                });
            }

            portfolioUserId = newSkill.PortfolioUserId;
        }

        newSkill.PortfolioUserId = portfolioUserId;

        _context.Skills.Add(newSkill);
        await _context.SaveChangesAsync();

        _cache.Remove(CacheKey);

        _logger.LogInformation(
            "Skills cache invalidated after adding a new skill.");

        return Ok(newSkill);
    }

    // PUT: api/skills/{id} - Authenticated access
    [Authorize]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateSkill(int id, Skill updatedSkill)
    {
        var skill = await _context.Skills.FindAsync(id);

        if (skill == null)
        {
            return NotFound(new
            {
                message = "Skill not found."
            });
        }

        var user = await GetCurrentUserAsync();

        if (user?.PortfolioUserId == null)
        {
            return Forbid();
        }

        // Only Admins or the portfolio owner can update this skill.
        if (!User.IsInRole("Admin") &&
            skill.PortfolioUserId != user.PortfolioUserId.Value)
        {
            return Forbid();
        }

        // Ownership is deliberately not changed by an update request.
        skill.Name = updatedSkill.Name;
        skill.Level = updatedSkill.Level;

        await _context.SaveChangesAsync();

        _cache.Remove(CacheKey);

        _logger.LogInformation(
            "Skills cache invalidated after updating skill {SkillId}.",
            id);

        return Ok(skill);
    }

    // DELETE: api/skills/{id} - Authenticated access
    [Authorize]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteSkill(int id)
    {
        var skill = await _context.Skills.FindAsync(id);

        if (skill == null)
        {
            return NotFound(new
            {
                message = "Skill not found."
            });
        }

        var user = await GetCurrentUserAsync();

        if (user?.PortfolioUserId == null)
        {
            return Forbid();
        }

        // Only Admins or the portfolio owner can delete this skill.
        if (!User.IsInRole("Admin") &&
            skill.PortfolioUserId != user.PortfolioUserId.Value)
        {
            return Forbid();
        }

        _context.Skills.Remove(skill);
        await _context.SaveChangesAsync();

        _cache.Remove(CacheKey);

        _logger.LogInformation(
            "Skills cache invalidated after deleting skill {SkillId}.",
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
