using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Orless.Api.Contracts;
using Orless.Api.Services;

namespace Orless.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/guidance")]
public class GuidanceController : ControllerBase
{
    /// <summary>Conteúdo educativo geral: o que fazer diante de uma compra não reconhecida.</summary>
    [HttpGet]
    public ActionResult<GuidanceResponse> Get() => Ok(SecurityGuidance.General());
}
