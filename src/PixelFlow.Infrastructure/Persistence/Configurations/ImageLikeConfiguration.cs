using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PixelFlow.Domain.Entities;

namespace PixelFlow.Infrastructure.Persistence.Configurations;

public sealed class ImageLikeConfiguration : IEntityTypeConfiguration<ImageLike>
{
    public void Configure(EntityTypeBuilder<ImageLike> b)
    {
        b.ToTable("image_likes");

        b.HasKey(x => new { x.ImageId, x.UserId });

        b.Property(x => x.CreatedAt)
            .IsRequired();

        b.HasOne<Image>()
            .WithMany()
            .HasForeignKey(x => x.ImageId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => x.UserId);
    }
}
