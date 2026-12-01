namespace Cike.OS.Runtime.Tools.Models
{
    public sealed record McpConnection(McpClient Client, IList<AIFunction> Tools) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            if (Client != null)
            {
                await Client.DisposeAsync();
            }
        }
    }
}
