using SpectroscopicAnalysis.Host.Data.Models;

namespace SpectroscopicAnalysis.Host.Data.Repositories;

/// <summary>判定标准仓储（表 Grading_Standard：查询、按牌号查重、新增与删除）。</summary>
public interface IGradingStandardRepository
{
    /// <summary>按类别、排序号、主键升序返回全部判定标准。</summary>
    IReadOnlyList<GradingStandard> GetAll();

    /// <summary>按 AlloyType（"类别-牌号"）精确查询单条判定标准（不存在返回 null）。</summary>
    GradingStandard? GetByAlloyType(string alloyType);

    /// <summary>新增一条判定标准（事务写入），返回自增主键 StandardID。</summary>
    long Insert(GradingStandard standard);

    /// <summary>按主键删除单条判定标准（事务写入）。</summary>
    void Delete(long standardId);

    /// <summary>返回表内记录总数。</summary>
    int Count();
}
