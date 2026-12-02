using Cike.Data.Domain.Repositories;
using Cike.EventBus.Local;
using Cike.OS.Application.Agents.Commands;
using Cike.OS.Application.Contracts.Agents.Dtos;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Memory;

namespace Cike.OS.Application.Agents;

/// <summary>
/// Agent 用例：Agent 工具与工具配置都是聚合内的子实体、随 Agent 的请求整体同步，没有独立用例。
/// 更新 / 删除前一律连同两个子集合加载：条目要处于跟踪状态，被移除后才会跟着软删。
/// </summary>
public class AgentCommandHandler(
    IRepository<AgentEntity, long> agentRepository,
    IReadOnlyRepository<ToolPackage, long> toolPackageRepository,
    IReadOnlyRepository<Tool, long> toolRepository,
    IRepository<MemoryEntry, long> memoryRepository,
    IMemoryVectorIndex memoryVectorIndex)
{
    [LocalEventHandler]
    public async Task CreateAsync(CreateAgentCommand command, CancellationToken cancellationToken = default)
    {
        var dto = command.Dto;
        await ValidateAsync(dto.Name, dto.Tools, dto.ToolConfigurations, null, cancellationToken);

        var agent = AgentEntity.Create(dto.Name, dto.Description, dto.Instructions, dto.Options, ToTools(dto.Tools));
        agent.SyncToolConfigurations(ToToolConfigurations(dto.ToolConfigurations));
        await agentRepository.InsertAsync(agent, cancellationToken: cancellationToken);
        command.Id = agent.Id;
    }

    [LocalEventHandler]
    public async Task UpdateAsync(UpdateAgentCommand command, CancellationToken cancellationToken = default)
    {
        var dto = command.Dto;
        var agent = await FindWithChildrenAsync(command.Id, cancellationToken)
            ?? throw new UserFriendlyException("Agent 不存在。");
        await ValidateAsync(dto.Name, dto.Tools, dto.ToolConfigurations, agent.Id, cancellationToken);

        agent.Update(dto.Name, dto.Description, dto.Instructions, dto.Options);
        agent.SyncTools(ToTools(dto.Tools));
        agent.SyncToolConfigurations(ToToolConfigurations(dto.ToolConfigurations));
        await agentRepository.UpdateAsync(agent, cancellationToken: cancellationToken);
    }

    [LocalEventHandler]
    public async Task DeleteAsync(DeleteAgentCommand command, CancellationToken cancellationToken = default)
    {
        // 名下的工具与配置随聚合一并软删，没有任何守护（会话仍可查看，只是不能再对话）；记忆条目与向量索引一并清掉
        var agent = await FindWithChildrenAsync(command.Id, cancellationToken)
            ?? throw new UserFriendlyException("Agent 不存在。");

        await agentRepository.DeleteAsync(agent, cancellationToken: cancellationToken);
        await memoryRepository.ExecuteDeleteAsync(x => x.AgentId == agent.Id, cancellationToken);
        await memoryVectorIndex.DeleteByAgentAsync(agent.TenantId, agent.Id, cancellationToken);
    }

    /// <summary>
    /// 创建 / 更新共用的数据校验：名称同租户内唯一（excludeId 排除自身）；整包绑定指向的工具包、单选指向的工具必须都存在；
    /// 同一工具包不能既整包绑定又单选其中的工具；配置的工具必须存在、在本次提交的绑定集内（单选的 + 整包包内的）、且声明了参数。
    /// 必填参数是否有值不在这里校验（运行时按工具当前定义解析）。软删过滤生效，并发窗口按 ADR 0001 接受。
    /// </summary>
    private async Task ValidateAsync(
        string name,
        List<SaveAgentToolDto> tools,
        List<SaveAgentToolConfigurationDto>? toolConfigurations,
        long? excludeId,
        CancellationToken cancellationToken)
    {
        if (await agentRepository.GetCountAsync(x => x.Name == name && x.Id != excludeId, cancellationToken) > 0)
        {
            throw new UserFriendlyException($"Agent「{name}」已存在。");
        }

        var packageIds = tools.Where(x => x.Type == AgentToolType.ToolPackage).Select(x => x.TargetId).Distinct().ToList();
        if (packageIds.Count > 0
            && await toolPackageRepository.GetCountAsync(x => packageIds.Contains(x.Id), cancellationToken) != packageIds.Count)
        {
            throw new UserFriendlyException("部分工具包不存在，请刷新后重新选择。");
        }

        var toolIds = tools.Where(x => x.Type == AgentToolType.Tool).Select(x => x.TargetId).Distinct().ToList();
        if (toolIds.Count == 0 && (toolConfigurations == null || toolConfigurations.Count == 0))
        {
            return;
        }

        // 单选工具与配置工具合成一批，一次投影取回所属工具包与参数定义（参数定义是 json 列，不能在 SQL 里数个数）
        var configurationToolIds = (toolConfigurations ?? []).Select(x => x.ToolId).Distinct().ToList();
        var candidateIds = toolIds.Union(configurationToolIds).Distinct().ToList();
        if (await toolRepository.GetCountAsync(x => candidateIds.Contains(x.Id), cancellationToken) != candidateIds.Count)
        {
            throw new UserFriendlyException("部分工具不存在，请刷新后重新选择。");
        }

        using var _ = toolRepository.BeginAsNoTracking();
        var candidates = await toolRepository.ToListAsync(
            toolRepository.GetQueryable()
                .Where(x => candidateIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.ToolPackageId, x.Parameters }),
            cancellationToken);

        // 工具属于哪个包在另一张表：取回后在内存比对
        if (packageIds.Count > 0 && candidates.Any(x => toolIds.Contains(x.Id) && packageIds.Contains(x.ToolPackageId)))
        {
            throw new UserFriendlyException("工具包已整包绑定，不能再单独绑定其中的工具。");
        }

        foreach (var configuration in toolConfigurations ?? [])
        {
            var candidate = candidates.First(x => x.Id == configuration.ToolId);
            var bound = toolIds.Contains(configuration.ToolId) || packageIds.Contains(candidate.ToolPackageId);
            if (!bound)
            {
                throw new UserFriendlyException($"工具「{candidate.Name}」未绑定，不能配置参数。");
            }

            if (candidate.Parameters.Count == 0)
            {
                throw new UserFriendlyException($"工具「{candidate.Name}」无需配置参数。");
            }
        }
    }

    /// <summary>连同工具与工具配置加载一个 Agent：都是这个聚合里的一级导航，通用仓储的预加载就够。</summary>
    private async Task<AgentEntity?> FindWithChildrenAsync(long id, CancellationToken cancellationToken)
    {
        var agents = await agentRepository.ToListAsync(
            agentRepository.WithDetails(x => x.Tools, x => x.ToolConfigurations).Where(x => x.Id == id), cancellationToken);
        return agents.FirstOrDefault();
    }

    private static IEnumerable<AgentTool> ToTools(List<SaveAgentToolDto> tools) =>
        tools.Select(x => AgentTool.Create(x.Type, x.TargetId));

    private static IEnumerable<AgentToolConfiguration> ToToolConfigurations(List<SaveAgentToolConfigurationDto>? toolConfigurations) =>
        (toolConfigurations ?? []).Select(x => AgentToolConfiguration.Create(x.ToolId, x.Values ?? []));
}
