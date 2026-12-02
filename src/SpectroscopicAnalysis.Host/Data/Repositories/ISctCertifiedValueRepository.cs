using SpectroscopicAnalysis.Host.Data.Models;

namespace SpectroscopicAnalysis.Host.Data.Repositories;

/// <summary>标准值仓储（查询 + 删除 + 注册期整批写入；编辑管理功能后续接入）。</summary>
public interface ISctCertifiedValueRepository
{
    IReadOnlyList<SctCertifiedValue> GetAll();

    /// <summary>按样品查询标准值（元素升序；样品详情面板用）。</summary>
    IReadOnlyList<SctCertifiedValue> GetBySampleId(string sampleId);

    /// <summary>按主键删除单条标准值。</summary>
    void Delete(long id);

    /// <summary>整批替换样品标准值（单事务：先删该样品旧行再批量插入，供注册/重录使用）。</summary>
    void ReplaceBySampleId(string sampleId, IReadOnlyList<SctCertifiedValue> values);

    /// <summary>按样品查询标准值，本体无行且存在兼任孪生（PairSampleId）时回退查孪生主样
    ///（孪生与主样为同一物理样品，标准值只存主样一份，孪生详情共享展示）。</summary>
    IReadOnlyList<SctCertifiedValue> GetBySampleIdOrPair(string sampleId, string? pairSampleId);
}
