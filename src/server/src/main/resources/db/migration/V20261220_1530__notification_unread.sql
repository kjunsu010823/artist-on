-- HUD counts unread notifications for one agency. Keep the feed's chronological index.
CREATE INDEX idx_notification_agency_read ON notification (agency_id, read_at);
