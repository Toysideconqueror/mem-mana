using System.Reflection;
using ClubRecruitment.API.Controllers;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace ClubRecruitment.API.Common;

/// <summary>Registers <see cref="DevController"/> only when the app runs in Development.</summary>
public sealed class DevOnlyControllers(IHostEnvironment environment) : ControllerFeatureProvider
{
    protected override bool IsController(TypeInfo typeInfo) =>
        base.IsController(typeInfo) && (typeInfo.AsType() != typeof(DevController) || environment.IsDevelopment());
}
