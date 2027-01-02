using Minioasis.Api.Authentication;
using Minioasis.Api.CatalogueLists.Endpoints;
using Minioasis.Api.Covers.Endpoints;
using Minioasis.Api.Deposits.Endpoints;
using Minioasis.Api.Fines.Endpoints;
using Minioasis.Api.History.Endpoints;
using Minioasis.Api.Items.Endpoints;
using Minioasis.Api.Loans.Endpoints;
using Minioasis.Api.Loans.Settings;
using Minioasis.Api.LostLoans.Endpoints;
using Minioasis.Api.Memberships.Endpoints;
using Minioasis.Api.Money.Endpoints;
using Minioasis.Api.Patrons.Endpoints;
using Minioasis.Api.Portraits.Endpoints;
using Minioasis.Api.Renewals.Endpoints;
using Minioasis.Api.Reservations.Endpoints;
using Minioasis.Api.Returns.Endpoints;
using Minioasis.Api.Shared.Calendar;
using Minioasis.Api.Shared.Errors;
using Minioasis.Api.Shared.Requests;
using Minioasis.Api.TelegramLinks.Endpoints;
using Minioasis.Api.Titles.Endpoints;
using Minioasis.Application;
using Minioasis.Files;
using Minioasis.Koha;
using Minioasis.Telegram;

// First, because the library reads the switch once (brief 002, part 7).
AppContext.SetSwitch(StaffAccessExtensions.BlockingRefreshSwitch, true);

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddLibraryCalendar(builder.Configuration);
builder.Services.AddLostBookCharge(builder.Configuration);
builder.Services.AddKohaIntegration(builder.Configuration);
builder.Services.AddFileStorage(builder.Configuration);
builder.Services.AddApiErrorContract();
builder.Services.AddJsonRequestBodies();
builder.Services.AddStaffAccess(builder.Configuration);
builder.Services.AddTelegram(builder.Configuration);

var app = builder.Build();

app.UseApiErrorContract();
app.UseStaffAccess();
app.UseRouting();
app.MapItemEndpoints();
app.MapPatronEndpoints();
app.MapLoanEndpoints();
app.MapRenewalEndpoints();
app.MapLostLoanEndpoints();
app.MapCoverEndpoints();
app.MapPortraitEndpoints();
app.MapReturnEndpoints();
app.MapHistoryEndpoints();
app.MapMoneyEndpoints();
app.MapTitleEndpoints();
app.MapCatalogueListEndpoints();
app.MapFineEndpoints();
app.MapDepositEndpoints();
app.MapReservationEndpoints();
app.MapMembershipEndpoints();
app.MapTelegramLinkEndpoints();

app.Run();
