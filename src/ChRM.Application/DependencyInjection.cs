using ChRM.Application.Admin;
using ChRM.Application.Bands;
using ChRM.Application.Songs;
using ChRM.Application.Churches;
using ChRM.Application.Elders;
using ChRM.Application.Common;
using ChRM.Application.Groups;
using ChRM.Application.Import;
using ChRM.Application.Notes;
using ChRM.Application.People;
using ChRM.Application.Profile;
using ChRM.Application.Schedule;
using ChRM.Application.ServiceTypes;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ChRM.Application;

// Ukázka: každá vrstva registruje své služby sama – Program.cs zůstává krátký.
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AppOptions>(configuration.GetSection(AppOptions.SectionName));
        services.AddSingleton<IAppClock, AppClock>();

        services.AddScoped<IPeopleService, PeopleService>();
        services.AddScoped<IGroupService, GroupService>();
        services.AddScoped<IAttendanceService, AttendanceService>();
        services.AddScoped<IServiceTypeService, ServiceTypeService>();
        services.AddScoped<LeaderLabels>();
        services.AddScoped<INoteService, NoteService>();
        services.AddScoped<IElderNoteService, ElderNoteService>();
        services.AddScoped<IElderBoardService, ElderBoardService>();
        services.AddScoped<IElderImportService, ElderImportService>();
        services.AddScoped<Chat.IChatService, Chat.ChatService>();
        services.AddScoped<ISongService, SongService>();
        services.AddScoped<IBandService, BandService>();
        services.AddScoped<IBandRotationService, BandRotationService>();
        services.AddScoped<IAccessService, AccessService>();
        services.AddScoped<IImportService, ImportService>();
        services.AddScoped<IMeService, MeService>();
        services.AddScoped<Bible.IBibleService, Bible.BibleService>();
        services.AddScoped<RoleRequests.IRoleRequestService, RoleRequests.RoleRequestService>();
        services.AddScoped<IChurchAdminService, ChurchAdminService>();
        services.AddScoped<IScheduleService, ScheduleService>();
        services.AddScoped<IScheduleColumnService, ScheduleColumnService>();
        services.AddScoped<IScheduleImportService, ScheduleImportService>();

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        return services;
    }
}
