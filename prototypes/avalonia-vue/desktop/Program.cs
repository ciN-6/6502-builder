// PROTOTYPE, jetable. Arguments : --locale=fr --speed=1000000 --instant --short --collide --stats --tab=1 --zoom=2 --shot=<png> --after=<s>
using Avalonia;
using AvaloniaVue;

App.Options = new Options(args);
AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace().StartWithClassicDesktopLifetime(args);
