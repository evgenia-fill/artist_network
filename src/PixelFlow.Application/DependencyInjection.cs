using Microsoft.Extensions.DependencyInjection;
using PixelFlow.Application.UseCases.Images;
using PixelFlow.Application.UseCases.Jobs;
using PixelFlow.Application.UseCases.Auth;
using PixelFlow.Application.UseCases.Friends;

namespace PixelFlow.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<RotateImageHandler>();
        services.AddScoped<FlipImageHandler>();
        services.AddScoped<AdjustImageHandler>();
        services.AddScoped<ResetImageHandler>();
        services.AddScoped<RestoreVersionHandler>();
        services.AddScoped<GetVersionsHandler>();
        services.AddScoped<UploadImageHandler>();
        services.AddScoped<GetImageFileHandler>();
        services.AddScoped<ApplyImageTemplateHandler>();
        services.AddScoped<CreateJobHandler>();
        services.AddScoped<GetJobHandler>();
        services.AddScoped<RegisterUserHandler>();
        services.AddScoped<AuthenticateUserHandler>();
        services.AddScoped<GetFriendsHandler>();
        services.AddScoped<AddFriendHandler>();
        
        return services;
    }
}