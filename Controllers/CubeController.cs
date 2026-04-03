using CubeManagerAPI.Services;
using Microsoft.AspNetCore.Mvc;
using OLAPGenerator.Models;

[ApiController]
[Route("api/[controller]")]
public class CubeController : ControllerBase
{
    private readonly CubeService _cubeService;

    public CubeController(CubeService cubeService)
    {
        _cubeService = cubeService;
    }

    [HttpPost("create")]
    public IActionResult CreateCube([FromBody] CubeRequest request)
    {
        try
        {
            _cubeService.CreateCube(request);
            return Ok(new { message = "Cube créé avec succès" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}