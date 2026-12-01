using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using TheSecret.Models.DTOs.Cakes;
using Xunit;

namespace TheSecret.Tests;

public class CustomOrderValidationTests
{
    private static bool IsValid(object model)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers();
        using var provider = services.BuildServiceProvider();
        var context = new ActionContext(new DefaultHttpContext { RequestServices = provider },
            new RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        provider.GetRequiredService<IObjectModelValidator>().Validate(context, null, "", model);
        return context.ModelState.IsValid;
    }

    [Fact]
    public void CakeReviewValidatesConstructorParametersWithoutThrowing()
    {
        Assert.True(IsValid(new ReviewCakeRequestDto(true, 4500, "Available")));
        Assert.True(IsValid(new ReviewCakeRequestDto(false, null, "Unavailable")));
        Assert.False(IsValid(new ReviewCakeRequestDto(true, 0, "Available")));
        Assert.False(IsValid(new ReviewCakeRequestDto(true, 4500, "")));
        Assert.False(IsValid(new ReviewCakeRequestDto(true, 4500, new string('a', 2001))));
    }

    [Fact]
    public void GiftReviewAndCheckoutValidateConstructorParametersWithoutThrowing()
    {
        Assert.True(IsValid(new ReviewGiftBoxDto(true, "Available")));
        Assert.False(IsValid(new ReviewGiftBoxDto(true, "")));
        Assert.False(IsValid(new ReviewGiftBoxDto(true, new string('a', 2001))));
        Assert.True(IsValid(new CustomOrderCheckoutDto(1, null, null)));
        Assert.False(IsValid(new CustomOrderCheckoutDto(0, null, null)));
    }
}
