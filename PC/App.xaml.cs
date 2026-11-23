using System.Configuration;
using System.Data;
using System.Windows;

namespace PC;

public partial class App : Application
{
	public TcpConnection CaptureStream { get; } = new(5092, 18580480);
}