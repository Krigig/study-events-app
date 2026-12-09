using System.ComponentModel.DataAnnotations;

namespace WebApi.Application.Exceptions;

/// <summary>Некорректные параметры постраничного запроса.</summary>
public sealed class InvalidPaginationException() : ValidationException(
    "Параметры пагинации некорректны: page должен быть >= 1, pageSize — от 1 до 100.");
