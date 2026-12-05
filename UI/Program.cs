// Giao diện web (Blazor Server): chạy `dotnet run` rồi mở http://localhost:5080
// Trang web gọi thẳng StudentService trong cùng tiến trình — không cần API riêng.
using StudentIndex.UI;
using StudentIndex.UI.Components;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5080");
builder.WebHost.UseStaticWebAssets(); // phục vụ blazor.web.js khi chạy bằng dotnet run (không publish)
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
// Một bộ dữ liệu dùng chung cho mọi tab trình duyệt, nạp sẵn dữ liệu mẫu.
builder.Services.AddSingleton(new AppState(Path.Combine(builder.Environment.ContentRootPath, "students.json"), Path.Combine(AppContext.BaseDirectory, "seed_data.json")));

var app = builder.Build();
app.MapStaticAssets();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
