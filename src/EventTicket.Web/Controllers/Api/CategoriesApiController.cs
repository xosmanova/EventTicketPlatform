using EventTicket.Application.Dtos;
using EventTicket.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.Web.Controllers.Api;

[Route("api/categories")]
[Tags("Categories")]
[AllowAnonymous]
public class CategoriesApiController(ICategoryService categoryService) : ApiControllerBase
{
    [HttpGet]
    [EndpointSummary("List categories")]
    [ProducesResponseType<IEnumerable<CategoryDto>>(StatusCodes.Status200OK)]
    public async Task<IEnumerable<CategoryDto>> GetCategories() =>
        (await categoryService.GetAllAsync()).Select(c => c.ToDto());
}
