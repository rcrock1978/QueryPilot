using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using QueryPilot.Domain.Queries;

namespace QueryPilot.Infrastructure.Persistence.Configurations;

internal sealed class QueryRequestConfiguration : IEntityTypeConfiguration<QueryRequest>
{
  public void Configure(EntityTypeBuilder<QueryRequest> b)
  {
    b.ToTable("query_request");
    b.HasKey(x => x.Id);
    b.Property(x => x.Id).HasColumnName("id");
    b.Property(x => x.TenantId).HasColumnName("tenant_id");
    b.Property(x => x.UserId).HasColumnName("user_id");
    b.Property(x => x.DatasourceId).HasColumnName("datasource_id");
    b.Property(x => x.Question).HasColumnName("question").IsRequired();
    b.Property(x => x.RedactionMapId).HasColumnName("redaction_map_id");
    b.Property(x => x.ConversationId).HasColumnName("conversation_id");
    b.Property(x => x.Status)
      .HasColumnName("status")
      .HasConversion(new EnumToStringConverter<QueryStatus>())
      .HasMaxLength(32);
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
  }
}

internal sealed class GeneratedQueryConfiguration : IEntityTypeConfiguration<GeneratedQuery>
{
  public void Configure(EntityTypeBuilder<GeneratedQuery> b)
  {
    b.ToTable("generated_query");
    b.HasKey(x => x.Id);
    b.Property(x => x.Id).HasColumnName("id");
    b.Property(x => x.QueryRequestId).HasColumnName("query_request_id");
    b.Property(x => x.SqlText).HasColumnName("sql_text").IsRequired();
    b.Property(x => x.Explanation).HasColumnName("explanation").IsRequired();
    b.Property(x => x.Confidence).HasColumnName("confidence").HasColumnType("numeric(4,3)");
    b.Property(x => x.GroundingCitations).HasColumnName("grounding_citations").HasColumnType("jsonb");
    b.Property(x => x.ValidationStatus)
      .HasColumnName("validation_status")
      .HasConversion(new EnumToStringConverter<ValidationStatus>())
      .HasMaxLength(16);
    b.Property(x => x.ValidationReasons).HasColumnName("validation_reasons").HasColumnType("jsonb");
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
  }
}

internal sealed class DisambiguationPromptConfiguration : IEntityTypeConfiguration<DisambiguationPrompt>
{
  public void Configure(EntityTypeBuilder<DisambiguationPrompt> b)
  {
    b.ToTable("disambiguation_prompt");
    b.HasKey(x => x.Id);
    b.Property(x => x.Id).HasColumnName("id");
    b.Property(x => x.QueryRequestId).HasColumnName("query_request_id");
    b.Property(x => x.Question).HasColumnName("question").IsRequired();
    b.Property(x => x.Options).HasColumnName("options").HasColumnType("jsonb");
    b.Property(x => x.CandidateInterpretations).HasColumnName("candidate_interpretations").HasColumnType("jsonb");
    b.Property(x => x.AnsweredOptionKey).HasColumnName("answered_option_key");
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
    b.Property(x => x.AnsweredAt).HasColumnName("answered_at");
  }
}

internal sealed class RedactionMapConfiguration : IEntityTypeConfiguration<RedactionMap>
{
  public void Configure(EntityTypeBuilder<RedactionMap> b)
  {
    b.ToTable("redaction_map");
    b.HasKey(x => x.Id);
    b.Property(x => x.Id).HasColumnName("id");
    b.Property(x => x.TenantId).HasColumnName("tenant_id");
    b.Property(x => x.EncryptedMap).HasColumnName("encrypted_map");
    b.Property(x => x.ExpiresAt).HasColumnName("expires_at");
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
  }
}
