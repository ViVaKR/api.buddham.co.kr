using Buddham.Core.Entities.Public;
using Buddham.Core.Schemas;

namespace Buddham.Shared.Extensions.Public;

public static class DailySutraExtensions
{
    extension(IQueryable<DailySutra> query)
    {
        /// <summary>
        /// 목록
        /// Embedding / SearchVector 등 무거운 컬럼은 제외
        /// </summary>
        /// <returns></returns>
        public IQueryable<DailySutraSchema.Response> AsSummary()
        {
            return query.Select(x => new DailySutraSchema.Response
            {
                Id = x.Id,
                Title = x.Title,
                Content = x.Content,
                Book = x.Book,
                Order = x.Order,
                UserId = x.UserId,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt,
            });
        }
    }

    extension(DailySutra entity)
    {
        /// <summary>
        /// 단건 조회
        /// </summary>
        public DailySutraSchema.Response AsDetail()
        {
            return new DailySutraSchema.Response
            {
                Id = entity.Id,
                Title = entity.Title,
                Content = entity.Content,
                Book = entity.Book,
                Order = entity.Order,
                UserId = entity.UserId,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
            };
        }

        /// <summary>
        /// 전체 덮어쓰기(Full Replace).
        /// 전체 패치
        /// embedding 이 null 이면 기존 Embedding 을 유지한다.
        /// </summary>
        public void ApplyUpdate(
            DailySutraSchema.Request request,
            DateTime now,
            float[]? embedding = null
        )
        {
            entity.Title = request.Title;
            entity.Content = request.Content;
            entity.Book = request.Book;
            entity.Order = request.Order;
            entity.UpdatedAt = now;

            if (embedding is not null)
                entity.Embedding = embedding;
        }
    }

    extension(DailySutraSchema.Request request)
    {
        /// <summary>
        /// 생성용 엔티티 변환. UserId 누락(Guid.Empty 저장)을 막기 위해 필수 인자로 받는다.
        /// </summary>
        public DailySutra ToEntity(Guid userId, DateTime now)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("UserId 가 필요합니다.", nameof(userId));

            return new DailySutra
            {
                UserId = userId,
                Title = request.Title,
                Content = request.Content,
                Order = request.Order,
                Book = request.Book,
                CreatedAt = now,
                UpdatedAt = null,
                Embedding = null
            };
        }
    }

}
