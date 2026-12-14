-- Unity -smokeNotificationHistory only. Use a disposable local QA DB.
-- SET @qa_user = the fresh user ID printed in the editor log before sourcing this file.
INSERT INTO notification (agency_id, type, message, link_target, created_at)
WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 35)
SELECT a.id,
       CASE i WHEN 35 THEN 'AUCTION_OUTBID' WHEN 34 THEN 'TRAINING_DONE'
              WHEN 33 THEN 'GIG_DONE' WHEN 32 THEN 'RANK_UP' ELSE 'PRODUCTION_DONE' END,
       CASE i WHEN 35 THEN '더 높은 입찰가가 나왔어요. 경매 화면의 반환 우편에서 받아 주세요.'
              WHEN 34 THEN '아티스트 훈련이 끝났어요.' WHEN 33 THEN '맡긴 일감이 끝났어요.'
              WHEN 32 THEN '아티스트의 세션 랭크가 올랐어요.' ELSE '곡 제작이 끝났어요.' END,
       CASE i WHEN 35 THEN 'Auction' WHEN 34 THEN 'Training' WHEN 33 THEN 'Gig'
              WHEN 32 THEN NULL ELSE 'Production' END, CURRENT_TIMESTAMP
FROM agency a CROSS JOIN n
WHERE a.user_id = @qa_user AND a.name LIKE 'NTest%'
  AND NOT EXISTS (SELECT 1 FROM notification WHERE agency_id = a.id)
ORDER BY i;
