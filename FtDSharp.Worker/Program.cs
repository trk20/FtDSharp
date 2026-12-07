using FtDSharp.Worker;

return args switch
{
    ["watch", var folder] when Directory.Exists(folder) => WatchMode.Run(folder),
    ["host", var mapLocation] => HostMode.Run(mapLocation),
    _ => Usage(),
};

static int Usage()
{
    Console.Error.WriteLine("usage: FtDSharp.Worker watch <project folder>");
    Console.Error.WriteLine("       FtDSharp.Worker host <map name or file>");
    return 2;
}
