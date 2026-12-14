
using ConnectHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ConnectHub.Infrastructure.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // Database Tables
        public DbSet<User> Users { get; set; }

        public DbSet<Conversation> Conversations { get; set; }

        public DbSet<ConversationParticipant> ConversationParticipants { get; set; }

        public DbSet<Message> Messages { get; set; }
        public DbSet<MessageAttachment> MessageAttachments { get; set; }
        public DbSet<MessageDeletion> MessageDeletions { get; set; }
        public DbSet<MessageReaction> MessageReactions { get; set; }
        public DbSet<StarredMessage> StarredMessages { get; set; }
        public DbSet<DevicePushSubscription> DevicePushSubscriptions { get; set; }
        public DbSet<CallLog> CallLogs { get; set; }
        protected override void OnModelCreating(
            ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.FullName)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(x => x.Email)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.HasIndex(x => x.Email)
                    .IsUnique();

                entity.Property(x => x.PasswordHash)
                    .IsRequired()
                    .HasMaxLength(500);

                entity.Property(x => x.ProfileImageUrl)
                    .HasMaxLength(500);
            });

            // Conversation Configuration
            modelBuilder.Entity<Conversation>(entity =>
            {
                entity.ToTable("Conversations");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.IsGroup)
                      .HasDefaultValue(false);

                entity.Property(x => x.CreatedAt)
                      .IsRequired();
            });

            // ConversationParticipant Configuration
            modelBuilder.Entity<ConversationParticipant>(entity =>
            {
                entity.ToTable("ConversationParticipants");

                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.Conversation)
                      .WithMany(x => x.Participants)
                      .HasForeignKey(x => x.ConversationId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.User)
                      .WithMany(x => x.ConversationParticipants)
                      .HasForeignKey(x => x.UserId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.ConversationId, x.UserId })
                      .IsUnique();

                entity.Property(x => x.DeletedAt)
                      .IsRequired(false);

                entity.Property(x => x.IsHidden)
                      .HasDefaultValue(false);
            });

            // Message Configuration
            modelBuilder.Entity<Message>(entity =>
            {
                entity.ToTable("Messages");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Content)
                      .IsRequired()
                      .HasMaxLength(5000);

                entity.Property(x => x.SentAt)
                      .IsRequired();

                entity.Property(x => x.IsDeletedForEveryone).HasDefaultValue(false);
                entity.Property(x => x.DeletedForEveryoneAt).IsRequired(false);

                entity.HasOne(x => x.Conversation)
                      .WithMany(x => x.Messages)
                      .HasForeignKey(x => x.ConversationId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.Sender)
                      .WithMany(x => x.SentMessages)
                      .HasForeignKey(x => x.SenderId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.ConversationId, x.SentAt });
                entity.HasOne(x => x.ReplyToMessage).WithMany()
                    .HasForeignKey(x => x.ReplyToMessageId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.ForwardedFromMessage).WithMany()
                    .HasForeignKey(x => x.ForwardedFromMessageId).OnDelete(DeleteBehavior.Restrict);
                entity.Property(x => x.EditedAt).IsRequired(false);
            });

            modelBuilder.Entity<MessageDeletion>(entity =>
            {
                entity.ToTable("MessageDeletions");
                entity.HasKey(x => x.Id);
                entity.HasIndex(x => new { x.MessageId, x.UserId }).IsUnique();
                entity.Property(x => x.DeletedAt).IsRequired();
                entity.HasOne(x => x.Message).WithMany(x => x.UserDeletions)
                    .HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.User).WithMany()
                    .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<MessageReaction>(entity =>
            {
                entity.ToTable("MessageReactions");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Emoji).IsRequired().HasMaxLength(16);
                entity.Property(x => x.CreatedAt).IsRequired();
                entity.HasIndex(x => new { x.MessageId, x.UserId, x.Emoji }).IsUnique();
                entity.HasOne(x => x.Message).WithMany(x => x.Reactions).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<StarredMessage>(entity =>
            {
                entity.ToTable("StarredMessages");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.StarredAt).IsRequired();
                entity.HasIndex(x => new { x.MessageId, x.UserId }).IsUnique();
                entity.HasOne(x => x.Message).WithMany(x => x.StarredByUsers).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<DevicePushSubscription>(entity =>
            {
                entity.ToTable("DevicePushSubscriptions");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Endpoint).IsRequired().HasMaxLength(2048);
                entity.Property(x => x.EndpointHash).IsRequired().HasMaxLength(64);
                entity.Property(x => x.P256DH).IsRequired().HasMaxLength(500);
                entity.Property(x => x.Auth).IsRequired().HasMaxLength(500);
                entity.Property(x => x.CreatedAt).IsRequired();
                entity.HasIndex(x => x.EndpointHash).IsUnique();
                entity.HasIndex(x => x.UserId);
                entity.HasOne<User>().WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<CallLog>(entity =>
            {
                entity.ToTable("CallLogs");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Status).IsRequired().HasMaxLength(20);
                entity.Property(x => x.StartedAt).IsRequired();
                entity.HasIndex(x => new { x.ConversationId, x.StartedAt });
                entity.HasOne<Conversation>().WithMany()
                    .HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<User>().WithMany()
                    .HasForeignKey(x => x.CallerId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<User>().WithMany()
                    .HasForeignKey(x => x.ReceiverId).OnDelete(DeleteBehavior.Restrict);
            });

            // Message attachment configuration
            modelBuilder.Entity<MessageAttachment>(entity =>
            {
                entity.ToTable("MessageAttachments");
                entity.HasKey(x => x.Id);

                entity.Property(x => x.OriginalFileName)
                    .IsRequired().HasMaxLength(255);
                entity.Property(x => x.StoredFileName)
                    .IsRequired().HasMaxLength(255);
                entity.Property(x => x.ContentType)
                    .IsRequired().HasMaxLength(150);
                entity.Property(x => x.AttachmentType)
                    .IsRequired().HasMaxLength(30);
                entity.Property(x => x.StoragePath)
                    .IsRequired().HasMaxLength(500);
                entity.Property(x => x.FileSizeBytes).IsRequired();
                entity.Property(x => x.UploadedAt).IsRequired();

                entity.HasOne(x => x.Message)
                    .WithMany(x => x.Attachments)
                    .HasForeignKey(x => x.MessageId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(x => x.MessageId);
            });

        }
    }
}
