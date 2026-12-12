namespace Zhiku;
public static class App
{
    [System.STAThread]
    public static void Main()
    {
        var app = new System.Windows.Application();
        app.Run(new MainWindow());
    }
}

